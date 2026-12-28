package com.kixha.tumblo

import android.content.Context
import android.graphics.*
import android.view.View
import kotlin.math.*

/** Orthographic projection of the same convex hull used for contact queries. */
internal class FacetedView(context:Context):View(context){
    private var model:Solid?=null
    private var frame:Scene?=null
    private var palette=Palette(0f)
    private val paint=Paint(Paint.ANTI_ALIAS_FLAG)
    private val path=Path()
    private val glyphMatrix=Matrix()
    private val axes=FloatArray(9).apply{this[8]=1f}
    private val rim=CornerPathEffect(.035f)
    private val digits=Paint(Paint.ANTI_ALIAS_FLAG).apply{
        textAlign=Paint.Align.CENTER
        typeface=Typeface.create("sans-serif",Typeface.BOLD)
        textSize=128f
    }
    private val sun=V(-.44f,.8f,-.41f).unit()
    init{importantForAccessibility=IMPORTANT_FOR_ACCESSIBILITY_NO}
    fun present(solid:Solid,scene:Scene){
        if(palette.light!=scene.light)palette=Palette(scene.light)
        model=solid;frame=scene;invalidate()
    }
    override fun onDraw(c:Canvas){
        val s=frame?:return
        val solid=model?:return
        val n=s.shots.size
        val scale=width/when(n){1->s.span*1.15f;in 2..4->5.88f;else->8.82f}
        for(v in s.shots.sortedBy{it.y+.24f*it.z}){
            val u=scale*(1f-(if(n==1).31f else .19f)*v.zoom)
            c.save()
            c.translate(width*.5f+v.x*u,height*.5f+v.z*u)
            c.scale(u,u)
            drawDie(c,solid,v,s,palette)
            c.restore()
        }
    }
    private fun text(c:Canvas,label:String,x:Float,y:Float,r:Float,color:Int){
        val scale=min(1.26f*r/128f,1.84f*r/max(1f,digits.measureText(label)))
        c.save()
        c.translate(x,y)
        c.scale(scale,scale)
        digits.color=color
        c.drawText(label,0f,-(digits.ascent()+digits.descent())*.5f,digits)
        c.restore()
    }
    private fun drawDie(c:Canvas,solid:Solid,v:Shot,s:Scene,p:Palette){
        val air=(v.y-solid.height(v.pose)).coerceAtLeast(0f)
        val gold=if(v.value==solid.sides)s.amber else 0f
        val tint=blend(p.accent,p.gold,gold)
        val drop=blend(p.shadow,tint,if(gold>0f)s.halo*.7f else 0f)
        paint.style=Paint.Style.FILL
        paint.pathEffect=null
        paint.color=Color.WHITE
        paint.alpha=(161/(1+air)).toInt()
        paint.shader=RadialGradient(.04f,.11f,(if(solid.n==10 || solid.n==4)1.3f else 1.54f)+air*.12f,intArrayOf(drop,drop,drop and 0x00ffffff),
            floatArrayOf(0f,.41f,1f),Shader.TileMode.CLAMP)
        c.drawCircle(.06f,.15f,1.6f+air*.12f,paint)
        paint.shader=null
        paint.alpha=255
        c.translate(0f,-air*.28f*v.zoom)
        val k=1f-.03f*s.press
        c.scale(k,k)
        val q=Q.turn(com.kixha.tumblo.X,when(solid.n){
            4->-.65f+.36f*v.zoom
            2->-.17f-.13f*v.zoom
            3->-.68f+.4f*v.zoom
            else->-.27f*v.zoom
        })*v.pose
        val top=solid.highest(q)
        val edge=blend(0xff111924.toInt(),0xff829bb5.toInt(),s.light)
        val highlight=blend(0xff8796a6.toInt(),Color.WHITE,s.light)
        val dark=blend(0xff141922.toInt(),0xff8fa7c3.toInt(),s.light)
        val bright=blend(0xff4b5564.toInt(),Color.WHITE,s.light)
        val facets=solid.facets
        val drum=solid.barrel && v.zoom<.18f
        if(drum) {
            c.save()
            c.scale(1f-.12f*v.zoom,1f-.13f*v.zoom)
            paint.pathEffect=null
            paint.style=Paint.Style.FILL
            val metal=blend(dark,bright,.5f)
            paint.shader=LinearGradient(0f,-.91f,0f,.91f,intArrayOf(
                edge,metal,highlight,bright,metal,dark,edge),
                floatArrayOf(0f,.09f,.23f,.37f,.62f,.91f,1f),Shader.TileMode.CLAMP)
            c.drawRoundRect(-1.22f,-.91f,1.22f,.91f,.29f,.29f,paint)
            paint.shader=null
            paint.color=blend(edge,metal,.32f)
            c.drawRoundRect(-1.1f,-.88f,1.1f,.88f,.17f,.17f,paint)
            paint.shader=LinearGradient(0f,-.84f,0f,.84f,intArrayOf(
                dark,metal,bright,highlight,bright,metal,dark),
                floatArrayOf(0f,.09f,.28f,.44f,.68f,.9f,1f),Shader.TileMode.CLAMP)
            c.drawRoundRect(-1.03f,-.86f,1.03f,.86f,.15f,.15f,paint)
            paint.shader=null
            paint.strokeWidth=.018f
            paint.color=blend(metal,edge,.45f)
            for(z in floatArrayOf(-.7f,-.81f,.7f,.81f))c.drawLine(-.99f,z,.99f,z,paint)
            paint.color=tint
            for(a in listOf(-1f,1f))c.drawRoundRect(1.13f*a-.038f,-.18f,1.13f*a+.038f,.18f,.036f,.036f,paint)
            c.restore()
        }
        if(!drum)for(i in facets.indices){
            val f=facets[i]
            val normal=q.rotate(f.normal)
            if(normal.y<=.0005f)continue
            path.rewind()
            var first=true
            for(pt in f.corners){
                val a=q.rotate(pt)
                if(first){path.moveTo(a.x,a.z);first=false}else path.lineTo(a.x,a.z)
            }
            path.close()
            val l=((normal dot sun)*.68f+normal.y*.26f+.11f).coerceIn(0f,1f)
            val center=q.rotate(f.center)
            val central=i==top
            val surface=blend(dark,bright,l)
            val body=if(central)blend(surface,tint,(.055f+gold*.11f)*(1-v.zoom)) else surface
            paint.pathEffect=if(solid.n<24)rim else null
            paint.style=Paint.Style.FILL
            val r=f.radius
            paint.shader=if((solid.barrel||solid.n>32)&&i<solid.n)null else LinearGradient(
                center.x-r,center.z-r,center.x+r,center.z+r,
                blend(body,highlight,.13f+.16f*l),blend(body,dark,.17f),Shader.TileMode.CLAMP)
            paint.color=body
            c.drawPath(path,paint)
            paint.shader=null
            paint.style=Paint.Style.STROKE
            paint.strokeJoin=Paint.Join.ROUND
            paint.strokeWidth=if(solid.barrel).009f else .022f
            paint.color=blend(edge,body,.25f)
            c.drawPath(path,paint)
            if(!solid.barrel){
                paint.strokeWidth=.009f
                paint.color=blend(highlight,body,.35f)
                c.drawPath(path,paint)
            }
            if(solid.barrel || i>=solid.n || normal.y<.26f)continue
            if(central && (solid.n>20 || solid.n==3) && v.zoom<.65f)continue
            val viewing=if(central)1f else normal.y
            val ink=if(central)tint else blend(body,p.fg,.49f*viewing)
            if(s.idle>.5f && central) {
                paint.color=ink
                paint.strokeWidth=.04f
                c.drawCircle(center.x,center.z,r*.19f,paint)
            }else if(s.idle<.5f && (central||solid.n<=32)){
                val size=if(central)r*.87f else r*.7f
                val (right,lower)=solid.lettering[i]
                val a=q.rotate(right)
                val b=q.rotate(lower)
                axes[0]=a.x; axes[1]=b.x; axes[2]=center.x
                axes[3]=a.z; axes[4]=b.z; axes[5]=center.z
                glyphMatrix.setValues(axes)
                c.save()
                c.concat(glyphMatrix)
                text(c,((i+v.offset)%solid.n+1).toString(),0f,0f,size,ink)
                c.restore()
            }
        }
        if(drum || ((!solid.barrel&&solid.n>20||solid.n==3)&&v.zoom<.65f)){
            val reveal=if(solid.barrel)1f else 1f-step(v.zoom,.2f,.65f)
            c.save()
            c.scale(reveal,reveal)
            val w=if(solid.barrel).99f else .53f
            val h=if(solid.barrel).44f else .39f
            paint.style=Paint.Style.FILL
            paint.pathEffect=null
            paint.color=blend(p.bg,bright,.28f)
            c.drawRoundRect(-w,-h,w,h,.17f,.17f,paint)
            paint.style=Paint.Style.STROKE
            paint.strokeWidth=.024f
            paint.color=blend(edge,tint,.48f)
            c.drawRoundRect(-w,-h,w,h,.17f,.17f,paint)
            val label=when{
                s.idle>.5f -> "–"
                v.zoom>.15f && solid.barrel -> "···"
                v.value.signum()>0 -> v.value.short(6)
                else -> ((top+v.offset)%solid.n+1).toString()
            }
            val size=min(w*.91f,.43f)
            val sizeLimit=if(solid.barrel)min(.48f,1.73f*w/max(1f,digits.measureText(label)/128f))/min(1.26f,1.84f/max(1f,digits.measureText(label)/128f)) else size
            text(c,label,0f,0f,sizeLimit,tint)
            c.restore()
        }
    }
}
