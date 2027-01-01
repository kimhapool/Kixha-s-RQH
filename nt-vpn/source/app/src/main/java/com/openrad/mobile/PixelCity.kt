package com.openrad.mobile

import android.graphics.Bitmap
import androidx.compose.ui.graphics.asImageBitmap
import kotlin.math.*
import kotlin.random.Random

// 원본 해상도에서 설계한 스프라이트. 각 레이어를 한 번 만든 뒤 장면에서는 위치와 조명만 바꾼다.
internal class Tiles(val w:Int,val h:Int) {
    private val data=IntArray(w*h)
    fun dot(x:Int,y:Int,c:Int) { if(x in 0 until w && y in 0 until h) data[y*w+x]=c or (255 shl 24) }
    fun rect(x:Int,y:Int,width:Int,height:Int,c:Int) {
        val a=x.coerceIn(0,w);val b=(x+width).coerceIn(0,w)
        if(b<=a)return
        for(row in max(0,y) until min(y+height,h)) data.fill(c or (255 shl 24),row*w+a,row*w+b)
    }
    fun line(x:Int,y:Int,u:Int,v:Int,c:Int){
        val n=max(abs(u-x),abs(v-y)).coerceAtLeast(1)
        for(t in 0..n)dot(x+((u-x)*t.toFloat()/n).roundToInt(),y+((v-y)*t.toFloat()/n).roundToInt(),c)
    }
    fun oval(x:Int,y:Int,rx:Int,ry:Int,c:Int){
        for(d in -ry..ry){
            val span=(rx*sqrt(1.0-d*d.toDouble()/(ry*ry))).roundToInt()
            rect(x-span,y+d,span*2+1,1,c)
        }
    }
    fun build()=Bitmap.createBitmap(data,w,h,Bitmap.Config.ARGB_8888).asImageBitmap()
}

internal class PixelCity(val dark:Boolean) {
    fun c(day:Int,night:Int)=if(dark)night else day
    private val black=c(0x152946,0x0e1027)
    private val ink=c(0x253e60,0x1a1b40)
    private val slate=c(0x4b6385,0x313765)
    private val metal=c(0x92abc4,0x646da1)
    private val paper=c(0xfffaf0,0xb6d2f1)
    private val red=c(0xed4339,0xee3763)
    private val edge=c(0xffaa6b,0xff8774)
    private val gold=c(0xffd470,0xffbf67)
    private val mint=c(0x48dfd0,0x4deac6)
    private val bright=c(0xffffff,0xffedbe)
    private fun blend(a:Int,b:Int,t:Float):Int {
        fun part(s:Int) = ((a shr s and 255)*(1-t)+(b shr s and 255)*t).roundToInt() shl s
        return part(16) or part(8) or part(0)
    }
    // 하늘, 구름과 건물은 서로 다른 깊이에서 표시된다.
    val sky=Tiles(240,176).apply {
        val top=c(0x7bcafb,0x121940)
        val middle=c(0xb4ebff,0x304482)
        val rim=c(0xffedc4,0xff8b97)
        for(y in 0..150)rect(0,y,240,1,if(y<75)blend(top,middle,(y/3*3)/75f) else blend(middle,rim,((y-75)/3*3)/75f))
        val rng=Random(77)
        if(dark){
            repeat(95) {
                val x=rng.nextInt(240); val y=rng.nextInt(100)
                if(x>117 || y>67)dot(x,y,if(it%5==0)0x96e9ff else 0x727db8)
            }
            oval(149,44,14,14,0x384b87)
            oval(149,44,11,11,0x6374ad)
            oval(149,44,9,9,0xffefb2)
            oval(152,41,8,8,0x293975)
            line(133,32,137,32,0xd5fdff);line(135,30,135,34,0xd5fdff)
        } else {
            oval(149,45,15,15,0xffedb0);oval(149,45,12,12,0xffffe0)
            for(x in -18..18 step 36)rect(149+x-1,45,3,1,0xffffef)
            rect(149,27,1,3,0xffffef)
        }
    }.build()

    private fun cloud(width:Int,ht:Int,seed:Int):androidx.compose.ui.graphics.ImageBitmap {
        val rng=Random(seed)
        return Tiles(width,ht).apply {
            val rim=c(0xffffff,0xa683c1)
            val top=c(0xfffcef,0x6c67a4)
            val mid=c(0xffe8d3,0x4a4d8a)
            val base=c(0xc3dafa,0x363e7b)
            fun puff(x:Int,y:Int,r:Int) {
                oval(x,y,r,r,rim)
                oval(x-1,y+2,r,r-1,top)
                oval(x-3,y+5,r-1,r-2,mid)
                oval(x-4,y+8,r-2,r-2,base)
            }
            val y=ht-6
            rect(4,y,width-9,2,mid)
            for(i in 0..10) {
                val x=(width*(i+1)/12f).toInt()
                val amp=sin((i+1)*PI/12)
                val radius=(amp*ht*(.18f+.19f*rng.nextFloat())).toInt().coerceAtLeast(3)
                puff(x,y-(radius*1.2f).toInt()+rng.nextInt(3),radius)
            }
            for(i in 0..10) puff(rng.nextInt(9,width-8),y,rng.nextInt(3,8))
            rect(2,ht-5,width-4,2,top)
            rect(10,ht-3,width-18,2,mid)
            rect(17,ht-1,width-31,1,base)
        }.build()
    }
    val cloudA=cloud(103,41,420)
    val cloudB=cloud(85,29,99)
    val cloudC=cloud(54,18,20)

    val town=Tiles(240,176).apply {
        val rng=Random(987)
        // 멀리 보이는 산과 강 건너 스카이라인
        for(x in 0..239) {
            val ridge=(110+7*sin(x*.039f)+2*sin(x*.19f)+rng.nextInt(3)).toInt()
            rect(x,ridge,1,150-ridge,c(0x8cbed7,0x685381))
            rect(x,ridge+7,1,150-ridge,c(0x78a6c8,0x524976))
        }
        for(depth in 0..2){
            var x=-1
            while(x<240){
                val height=rng.nextInt(10,34)+(2-depth)*4
                val y=146-height-depth+if(x in 81..139) 8 else 0
                val width=rng.nextInt(4,10)+depth*2
                val front=when(depth){0->c(0xa5c7dd,0x484775);1->c(0x7da4c5,0x383862);else->c(0x547aa0,0x242851)}
                val side=when(depth){0->c(0x81a9ce,0x3f396c);1->c(0x4f7fac,0x242a56);else->c(0x334f79,0x181f42)}
                rect(x,y,width,146-y,front);rect(x,y,width/3,146-y,side)
                rect(x,y,width,1,c(0xe4f5f6,0x946589))
                if(rng.nextBoolean())rect(x+1,y-2,width/2,2,side)
                if(width>10)line(x+3,y-6,x+3,y-1,side)
                val step=if(width>8)3 else 2
                for(u in x+1 until x+width-1 step step)for(v in y+2 until 144 step 3){
                    val a=rng.nextInt(12)
                    val color=when {a<2->c(0xe8f9ff,0xffc288);a<4->c(0x4a78a6,0x63b9ce);else->side}
                    if(a<8)rect(u,v,step-1,1,color)
                }
                x+=width+rng.nextInt(3)
            }
        }
        // 강변 빌딩의 헬리패드, 창과 피뢰침
        fun highrise(x:Int,y:Int,width:Int,a:Int,b:Int) {
            rect(x,y,width,144-y,a);rect(x+width-4,y,4,144-y,b)
            rect(x+2,y-3,width-5,3,a);rect(x+3,y-4,width-8,1,b)
            rect(x+4,y-9,1,7,b);dot(x+4,y-9,red)
            for(v in y+2..141 step 4) {
                rect(x+1,v,width-6,2,b)
                for(u in x+1..x+width-6 step 3)if(rng.nextBoolean())rect(u,v,2,1,if(rng.nextBoolean())c(0xaedbec,0xffce86) else c(0xf5fbff,0x90e2db))
            }
        }
        highrise(60,91,13,c(0x6389aa,0x212752),c(0x3a608a,0x141539))
        highrise(147,87,15,c(0x6086a9,0x333563),c(0x345585,0x151c45))
        highrise(132,109,11,slate,ink)
        // 강 건너 현수교
        rect(0,142,240,1,black)
        rect(0,143,240,34,c(0x509bb7,0x233462))
        for(i in 0..265) {
            val x=rng.nextInt(240);val y=rng.nextInt(143,176)
            rect(x,y,rng.nextInt(1,8),1,if(i%5==0)c(0xfdeaa6,0xff986b) else c(0x9ad8db,0x4b6399))
        }
        for(x in listOf(88,126)) {
            rect(x,124,2,25,slate)
            rect(x,124,1,17,metal)
            dot(x,123,red)
            for(s in listOf(-1,1))for(i in 0..19) {
                val y=(126+12*(1-(1-i/19f).pow(2))).toInt()
                dot(x+i*s,y,slate)
                if(i%4==0)rect(x+i*s,y,1,140-y,slate)
            }
        }
        rect(74,140,70,2,ink)
        for(i in 0..6)rect(80+i*9,139,2,1,gold)
    }.build()

    val station=Tiles(240,176).apply {
        val r=Random(24)
        fun block(x:Int,y:Int,width:Int,bottom:Int){
            rect(x,y,width,bottom-y,black)
            rect(x+1,y+2,width-2,bottom-y-3,ink)
            rect(x+width-8,y+3,7,bottom-y-3,slate)
            rect(x-1,y,width+2,2,black)
            rect(x,y,width,1,metal)
            for(row in y+6 until bottom-3 step 7) {
                rect(x+2,row,width-12,5,black)
                for(col in x+3 until x+width-13 step 5) {
                    val cl=when(r.nextInt(5)){0->gold;1->c(0xb4f5f3,0xff8569);else->c(0x658db0,0x333860)}
                    rect(col,row+1,3,3,cl);dot(col,row+1,paper)
                }
            }
        }
        // 접속국의 유리창과 서버 랙
        block(-6,103,30,176);block(14,117,44,176);block(45,134,26,176)
        rect(13,115,47,2,ink);rect(14,115,44,1,paper)
        for(x in 20..45 step 6) {
            rect(x,121,5,13,black);rect(x,122,4,10,slate)
            for(y in 123..131 step 3)rect(x,y,3,1,metal)
        }
        rect(3,91,1,12,ink);rect(11,84,1,19,black);rect(6,88,11,1,ink)
        rect(7,92,8,1,ink);dot(11,83,red)
        // 위성 안테나
        rect(32,112,13,3,black);rect(35,107,5,5,ink)
        line(32,112,38,103,black);line(44,112,38,103,black)
        for(i in 0..18){
            val d=i-9
            val y=98+(d*.75f).roundToInt()
            val depth=(7f*(1-d*d/90f)).roundToInt()+1
            line(39+d,y,39+d,y+depth+1,black)
            line(39+d,y,39+d,y+depth-1,slate)
            dot(39+d,y+1,metal);dot(39+d,y,paper)
        }
        line(30,91,44,92,paper);line(44,92,48,105,paper)
        line(39,98,44,92,ink);rect(43,90,3,3,black);dot(44,91,bright)
        // 송신탑의 홍백색 강철 트러스와 정비 발판
        block(166,124,69,176);block(224,103,24,176)
        rect(174,120,49,4,black);rect(174,120,49,1,metal)
        fun half(y:Int)=(1.6f+((y-55).coerceAtLeast(0)/65f).pow(1.9f)*15).toInt()
        for(y in 55..119){
            val d=half(y)
            val col=if(((y-55)/12)%2==0)red else paper
            for(s in listOf(-1,1)) {
                val x=192+s*d
                rect(x-1,y,3,1,black);rect(x-1,y,2,1,col)
                if(s<0)dot(x-1,y,if(col==red)edge else bright)
            }
        }
        for(y in 55..110 step 10){
            val col=if(((y-55)/10)%2==0)red else metal
            val a=half(y)-1;val b=half(y+10)-1
            line(192-a,y,192+b,y+10,col);line(192+a,y,192-b,y+10,col)
            rect(191-a,y,2*a+3,1,black)
        }
        rect(191,40,3,17,black);rect(192,40,1,16,paper)
        for(y in 42..54 step 5)rect(192,y,1,3,red)
        rect(191,39,3,2,red)
        for(y in listOf(59,79,99)){
            val d=half(y)+4
            rect(192-d,y,2*d+1,3,black);rect(192-d,y,2*d+1,1,paper)
            rect(192-d,y-3,2*d+1,1,slate)
            for(s in listOf(-1,1)) {
                val x=192+s*d
                rect(x-1,y-8,3,9,black);rect(x-1,y-7,2,6,metal);rect(x-1,y-7,1,4,paper)
                dot(x,y+1,gold)
            }
        }
        for(x in 168..226 step 4)rect(x,117,1,7,black)
        rect(168,117,60,1,ink)
        // 전력선과 전경 철로
        for(i in 0..65){
            val k=i/65f
            val y=(79+23*k+12*sin(PI*k)).toInt()
            dot(202+i,y,ink);dot(202+i,y+3,ink)
        }
        for(i in 0..57) {
            val k=i/57f
            dot(i,(87+45*k+16*sin(PI*k)).roundToInt(),black)
        }
        for(x in 0..240 step 39) {
            rect(x,163,5,13,black)
            rect(x,165,1,11,slate)
            line(x,172,x+9,164,black)
        }
        rect(0,160,240,2,metal);rect(0,162,240,4,black)
        for(x in 0..240 step 6)rect(x,163,4,1,slate)
        for(x in 3..240 step 51) {
            rect(x,137,2,24,black);rect(x+1,137,1,17,slate)
            rect(x-3,137,10,1,black)
        }
        rect(0,140,240,1,ink)
    }.build()

    val train=Tiles(174,18).apply {
        for(i in 0..3) {
            val x=i*43
            rect(x+1,6,43,9,black)
            rect(x+2,4,40,12,black)
            rect(x+3,4,38,10,paper);rect(x+2,6,40,9,paper)
            rect(x+1,11,42,2,red)
            rect(x+6,2,10,2,slate);rect(x+30,2,8,2,slate)
            rect(x+5,15,5,2,black);rect(x+31,15,5,2,black)
            for(k in 0..5){
                val a=x+4+6*k
                rect(a,6,5,4,ink)
                rect(a+1,7,3,2,if(dark)gold else 0x79aacc)
                if(k==1||k==4) {rect(a-1,5,1,10,slate);rect(a+4,5,1,10,slate)}
            }
        }
        rect(170,6,3,5,ink);rect(171,12,2,2,bright)
    }.build()
}
