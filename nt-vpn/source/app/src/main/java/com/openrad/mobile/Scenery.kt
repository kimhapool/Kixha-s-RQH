package com.openrad.mobile

import androidx.compose.animation.core.*
import androidx.compose.animation.Crossfade
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.Image
import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.foundation.layout.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clipToBounds
import androidx.compose.ui.geometry.*
import androidx.compose.ui.graphics.*
import androidx.compose.ui.graphics.drawscope.*
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.res.painterResource
import kotlinx.coroutines.flow.first
import kotlin.math.*

private val ice=Color(0xff67efff)
private val amber=Color(0xffffb235)
private val emerald=Color(0xff43ffbe)
private fun Float.unit()=coerceIn(0f,1f)
private fun Float.wave()=.5f+.5f*sin(this)
private fun Offset.blend(end:Offset,t:Float) = this+(end-this)*t
private fun arc(a:Offset,b:Offset,c:Offset,t:Float)=a.blend(b,t).blend(b.blend(c,t),t)

private fun DrawScope.flare(p:Offset,hue:Color,r:Float,strength:Float=1f) {
    if(r<=0f||strength<=.002f) return
    val k=strength.unit()
    drawCircle(Brush.radialGradient(listOf(Color.White.copy(k),hue.copy(.76f*k),hue.copy(.18f*k),hue.copy(0f)),p,r),r,p)
    drawCircle(Color.White.copy(k),r*.124f,p)
    drawLine(Color.White.copy(k*.76f),p-Offset(r*.88f,0f),p+Offset(r*.88f,0f),r*.045f,StrokeCap.Round)
}

private fun DrawScope.echo(p:Offset,hue:Color,age:Float,max:Float) {
    if(age<=0f||age>=1f) return
    val a=(1f-age).pow(1.6f)
    val r=max*(1-(1-age).pow(2f))
    drawCircle(hue.copy(a*.28f),r,p,style=Stroke(max*.095f))
    drawCircle(Color.White.copy(a),r,p,style=Stroke(max*.025f))
}
private fun DrawScope.impact(p:Offset,hue:Color,age:Float) {
    if(age<=0f||age>1f)return
    val u=size.width
    val k=1f-age
    flare(p,hue,u*(.045f+age*.12f),k)
    echo(p,hue,age,u*.152f)
    repeat(22){i->
        val theta=i*2.4f
        val ray=Offset(cos(theta),sin(theta))
        val offset=ray*(u*(.04f+.073f*(i*13.51f).wave())*(1f-k*k))
        val at=p+offset+Offset(0f,u*.046f*age*age)
        drawLine(if(i%3==0) Color.White.copy(k) else hue.copy(k),at,at-ray*(u*.021f*k),u*.0032f,StrokeCap.Round)
    }
}

// 궤적, 밝은 선단, 그 뒤에 짧게 남는 입자는 동일한 베지어 곡선을 따른다.
private fun DrawScope.comet(start:Offset,control:Offset,end:Offset,progress:Float,hue:Color,energy:Float=1f) {
    if(progress<0f||progress>1.25f)return
    val w=size.width
    var last=arc(start,control,end,progress.unit())
    for(i in 1..30){
        val t=progress-i*.008f
        if(t<0) break
        if(t>1) continue
        val tail=arc(start,control,end,t)
        val b=(1-i/31f)*energy
        drawLine(hue.copy(.22f*b),tail,last,w*.033f*b,StrokeCap.Round)
        drawLine(hue.copy(.95f*b),tail,last,w*.011f*b,StrokeCap.Round)
        drawLine(Color.White.copy(.98f*b),tail,last,w*.005f*b,StrokeCap.Round)
        if(i%2==0) drawCircle(Color.White.copy(b),w*.0026f,tail+Offset(0f,sin(t*127f+i)*w*.031f*(1f-b)))
        last=tail
    }
    if(progress<=1f) flare(arc(start,control,end,progress),hue,w*.062f,energy)
}

private fun DrawScope.city(scene:PixelCity,t:Float,run:Boolean,online:Boolean) {
    val sx=size.width/240f
    val sy=size.height/176f
    fun sprite(img:ImageBitmap,x:Int=0,y:Int=0) = drawImage(img,
        dstOffset=androidx.compose.ui.unit.IntOffset((x*sx).roundToInt(),(y*sy).roundToInt()),
        dstSize=androidx.compose.ui.unit.IntSize((img.width*sx).roundToInt(),(img.height*sy).roundToInt()),
        filterQuality=FilterQuality.None)
    fun box(x:Int,y:Int,w:Int,h:Int,c:Color)=drawRect(c,Offset(x*sx,y*sy),Size(w*sx,h*sy))
    sprite(scene.sky)
    if(scene.dark){
        repeat(14){i->
            val x=116+(i*71)%120
            val y=6+(i*29)%64
            val alpha=(t*(1.6f+i%3)+i*2.5f).wave()
            box(x,y,1,1,Color.White.copy(alpha))
            if(alpha>.9f) {
                box(x-1,y,3,1,Color.White.copy(.42f))
                box(x,y-1,1,3,Color.White.copy(.42f))
            }
        }
        val f=(t+2.5f)%8
        if(f<1f&&run)repeat(12){
            val p=(f-.009f*it).unit()
            box((214-88*p).toInt(),(2+44*p).toInt(),2,1,Color.White.copy((1-it/12f)*sin(PI.toFloat()*f).unit()))
        }
    }
    fun roll(img:ImageBitmap,x:Int,y:Int,speed:Float){
        val a=(x+(speed*t).toInt()+img.width)%(240+img.width)-img.width
        sprite(img,a,y)
    }
    sprite(scene.cloudA,166+(sin(t*.10f)*18).toInt(),44)
    roll(scene.cloudB,-20,73,2.1f)
    roll(scene.cloudC,89,80,3.2f)
    if(run&&!scene.dark)repeat(5) { i->
        val x=((t*11+88).toInt()%320)-30+i*6
        val y=82-abs(i-2)*3+(sin(t+i*.32f)*2).toInt()
        val flap=(sin(t*7+i)*1.7f).roundToInt()
        val col=Color(0xff25466a)
        box(x,y,2,1,col)
        box(x-1,y+flap,1,1,col);box(x+2,y+flap,1,1,col)
    }
    sprite(scene.town)
    for(i in 0..19) {
        val a=(i*11+t*2.1f).wave()
        box(73+(i*27)%88,145+i%14,(1+4*a).toInt(),1,Color.White.copy(a*.7f))
    }
    sprite(scene.station)
    if(online)for(i in 0..4) for(k in 0..2) {
        val on=(t*6+i+k*7f).wave()>.36f
        box(20+i*6,123+k*3,3,1,if(on)emerald else Color(0xff18899a))
    }
    val trainX=if(run)((t*56+270)%602).roundToInt()-184 else 22
    if(trainX in -174..240) {
        sprite(scene.train,trainX,143)
        if(scene.dark)flare(Offset((trainX+172)*sx,156*sy),amber,sx*12,.7f)
    }
    // 교량 난간과 열차 신호등
    for(x in 0..240 step 8)box(x,158,1,3,Color(0xff1b2542))
    box(0,158,240,1,Color(0xff283554))
    repeat(4) { i->
        val x=4+i*71
        box(x,149,1,13,Color(0xff121d3b))
        box(x-1,148,3,6,Color(0xff0d1833))
        val lit=online || (trainX+176<x && trainX+201>x)
        box(x,if(lit)152 else 149,1,1,if(lit)emerald else Color(0xffff6d4c))
    }
}

@Composable
fun SignalLandscape(modifier:Modifier,online:Boolean,waiting:Boolean,ping:Int=0,peers:Int=0) {
    val night=isSystemInDarkTheme()
    val time=rememberInfiniteTransition(label="풍경").animateFloat(0f,180f,infiniteRepeatable(
        tween(180000,easing=LinearEasing)),label="전철과 구름")
    val transmit=remember { Animatable(if(online)1f else 0f) }
    val receive=remember { Animatable(if(online)1f else 0f) }
    val pulse=remember { Animatable(1f) }
    val changed=remember { Animatable(1f) }
    var previous by remember {mutableIntStateOf(peers)}
    var departing by remember { mutableStateOf(false) }
    val active=online || waiting
    LaunchedEffect(active){
        if(active) transmit.animateTo(1f,tween(1320,easing=LinearEasing))
        else transmit.animateTo(0f,tween(700,easing=FastOutSlowInEasing))
    }
    LaunchedEffect(online){
        if(online) {
            snapshotFlow { transmit.value }.first { it>=.81f }
            receive.animateTo(1f,tween(1210,easing=LinearEasing))
        } else receive.animateTo(0f,tween(480))
    }
    LaunchedEffect(ping){if(ping!=0){pulse.snapTo(0f);pulse.animateTo(1f,tween(1460,easing=LinearEasing))}}
    LaunchedEffect(peers) {
        if(previous!=peers) {
            departing=previous>peers
            previous=peers
            changed.snapTo(0f)
            changed.animateTo(1f,tween(1350,easing=LinearEasing))
        }
    }
    Crossfade(night,modifier.clipToBounds(),animationSpec=tween(500),label="도시의 낮과 밤"){ dark ->
        val scene=remember(dark){PixelCity(dark)}
        Box(Modifier.fillMaxSize()) {
            Canvas(Modifier.matchParentSize()) {
                val w=size.width
                val h=size.height
                val t=time.value
                val run=t>0f && t<180f
                val from=Offset(w*192.5f/240,h*39.5f/176)
                val to=Offset(w*44.5f/240,h*91.5f/176)
                val control=Offset(.56f*w,.33f*h)
                val back=Offset(.58f*w,.54f*h)
                val up=transmit.value
                val down=receive.value
                val carrier=if(dark) ice else Color(0xff006de8)
                val ack=if(dark)emerald else Color(0xff00b899)
                city(scene,t,run,online && down>.1f)
                val power=if(active)carrier else Color(0xffff683b)
                flare(from,power,w*.038f,.52f+.4f*(t*4f).wave())
                if(up>0f||down>0f) {
                    val extent=((up-.14f)*1.45f).unit()
                    val target=arc(from,control,to,extent)
                    val path=Path().apply {
                        moveTo(from.x,from.y)
                        val a=from.blend(control,extent)
                        quadraticTo(a.x,a.y,target.x,target.y)
                    }
                    drawPath(path,carrier.copy(.2f*up),style=Stroke(w*.012f))
                    drawPath(path,carrier.copy(.85f*up),style=Stroke(w*.0044f))
                    drawPath(path,Color.White.copy(.9f*up),style=Stroke(w*.0018f))
                    repeat(3) {i->
                        val age=(t*.61f+i/3f)%1f
                        if(run)echo(from,power,age,w*.117f*up)
                    }
                    if(active && up<1f) {
                        impact(from,carrier,up*1.8f)
                        comet(from,control,to,(up-.14f)*1.45f,carrier)
                    } else if(!active) {
                        comet(to,control,from,1f-extent,amber,up)
                        echo(from,amber,1-up,w*.20f)
                    }
                    if(up>=.76f) {
                        val a=((up-.76f)/.24f).unit()
                        flare(to,carrier,w*.066f,a)
                        if(run && waiting) {
                            echo(to,carrier,(t*.92f)%1f,w*.105f)
                            comet(from,control,to,(t%1.8f)/1.32f,carrier,.76f)
                        }
                    }
                    if(down>0f) {
                        val station=Offset(w*.143f,h*.728f)
                        flare(station,ack,w*.082f,down*.9f)
                        flare(from,ack,w*.049f,down)

                        if(online && down<1f) {
                            impact(to,ack,down*1.9f)
                            comet(to,back,from,(down-.07f)*1.58f,ack)
                            impact(from,ack,(down-.68f)*3.12f)
                        }
                        if(run && down>=1f){
                            val f=t%4.8f
                            comet(from,control,to,f/1.7f,carrier,.62f)
                            comet(to,back,from,(f-2.15f)/1.8f,ack,.49f)
                            echo(to,ack,(f-1.7f)/.8f,w*.059f)
                        }
                    }
                }
                val p=pulse.value
                if(p<1f) {
                    comet(from,control,to,p*2.4f,amber)
                    impact(to,amber,(p-.41f)*2.6f)
                    comet(to,back,from,(p-.45f)*2.3f,ice)
                    echo(from,ice,(p-.88f)*8f,.10f*w)
                }
                val c=changed.value
                if(c<1f) {
                    val dot=if(departing)amber else emerald
                    val endpoint=if(departing)from else to
                    if(departing)comet(to,back,from,c*1.6f,dot) else comet(from,back,to,c*1.6f,dot)
                    impact(endpoint,dot,(c-.60f)*2.5f)
                }
            }
        }
    }
}
