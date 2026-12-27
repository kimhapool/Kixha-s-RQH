package com.kixha.tumblo

import android.content.Context
import android.graphics.*
import android.view.*
import kotlin.math.*

internal fun blend(a:Int,b:Int,t:Float):Int {
    val u=t.coerceIn(0f,1f)
    fun channel(x:Int,y:Int)=(x+(y-x)*u).roundToInt()
    return Color.argb(channel(Color.alpha(a),Color.alpha(b)),channel(Color.red(a),Color.red(b)),
        channel(Color.green(a),Color.green(b)),channel(Color.blue(a),Color.blue(b)))
}
internal class Palette(val light:Float) {
    fun pick(a:Long,b:Long)=blend(a.toInt(),b.toInt(),light)
    val bg=pick(0xff2a2d32,0xfff5f8fc)
    val fg=pick(0xffe6e9ef,0xff102943)
    val secondary=pick(0xffa0a8b5,0xff50677e)
    val accent=pick(0xff00e5ff,0xff065fa7)
    val quiet=pick(0xff91a5ac,0xff516d75)
    val gold=pick(0xffffcd62,0xffaa4a00)
    val shadow=pick(0xff111418,0xffadbed3)
    val raised=pick(0xff40444b,0xffffffff)
}

internal open class Control(context:Context) : View(context) {
    val dp=resources.displayMetrics.density
    var ink=Palette(0f)
    var down=0f
    val focusRect=RectF()
    var canSwipe:(()->Boolean)?=null
    var onSwipe:((Long)->Unit)?=null
    private var x0=0f
    private var y0=0f
    private var swiped=false
    override fun performClick():Boolean=super.performClick()
    var pressedChanged: ((Boolean)->Unit)?=null
    init {
        setDefaultFocusHighlightEnabled(false)
        isClickable=true
        isFocusable=true
        isSoundEffectsEnabled=false
        importantForAccessibility=IMPORTANT_FOR_ACCESSIBILITY_YES
    }
    override fun getAccessibilityClassName():CharSequence="android.widget.Button"
    override fun setPressed(pressed:Boolean){
        if(isPressed==pressed)return
        super.setPressed(pressed)
        pressedChanged?.invoke(pressed)
    }
    protected open fun inside(x:Float,y:Float) = x>=0 && x<width && y>=0 && y<height
    private var activePointer=-1
    private val slop=ViewConfiguration.get(context).scaledTouchSlop
    override fun onTouchEvent(e:MotionEvent):Boolean {
        if(!isEnabled)return false
        when(e.actionMasked){
            MotionEvent.ACTION_DOWN->{
                if(!inside(e.x,e.y))return false
                activePointer=e.getPointerId(0)
                x0=e.x; y0=e.y
                swiped=false
                isPressed=true
                parent?.requestDisallowInterceptTouchEvent(true)
            }
            MotionEvent.ACTION_MOVE->{
                if(activePointer<0)return true
                if(canSwipe?.invoke()==true && abs(e.x-x0)>dp*40 && abs(e.x-x0)>1.3f*abs(e.y-y0))swiped=true
                if(swiped || e.x < -slop || e.x>width+slop || e.y < -slop || e.y>height+slop)isPressed=false
            }
            MotionEvent.ACTION_POINTER_DOWN, MotionEvent.ACTION_CANCEL->{
                activePointer=-1
                isPressed=false
                swiped=false
                parent?.requestDisallowInterceptTouchEvent(false)
            }
            MotionEvent.ACTION_UP->{
                val valid=activePointer==e.getPointerId(0)
                val tap=valid && isPressed && inside(e.x,e.y)
                activePointer=-1
                isPressed=false
                parent?.requestDisallowInterceptTouchEvent(false)
                if(valid && swiped)onSwipe?.invoke(if(e.x<x0)1L else -1L)
                else if(tap)performClick()
            }
        }
        return true
    }
    val brush=Paint(Paint.ANTI_ALIAS_FLAG)
    fun focusRing(c:Canvas,rect:RectF,radius:Float){
        if(!isFocused||isInTouchMode)return
        brush.style=Paint.Style.STROKE
        brush.color=ink.accent
        brush.strokeWidth=2*dp
        c.drawRoundRect(rect,radius,radius,brush)
        brush.style=Paint.Style.FILL
    }
    override fun onDraw(c:Canvas) {
        focusRect.set(dp,dp,width-dp,height-dp)
        focusRing(c,focusRect,.20f*width)
    }
}

internal class ThemeSwitch(context:Context):Control(context) {
    private val disk=Path()
    override fun onDraw(c:Canvas) {
        val m=ink.light
        val u=dp*(1f-.095f*down)
        val x=width*.5f
        val y=height*.5f
        brush.color=ink.fg
        brush.alpha=(255*.94f).roundToInt()
        if(m>.01f) {
            brush.style=Paint.Style.FILL
            brush.color=blend(ink.bg,0xffe4eef9.toInt(),m)
            c.drawCircle(x,y,19f*u,brush)
            brush.color=ink.accent
        }
        c.save()
        c.translate(x,y)
        c.scale(u,u)
        c.rotate(52f*m)
        brush.strokeCap=Paint.Cap.ROUND
        brush.strokeWidth=1.8f
        brush.style=Paint.Style.STROKE
        if(m<1f) {
            brush.alpha=((1f-m)*245).roundToInt()
            c.drawCircle(0f,0f,4.55f,brush)
            repeat(8) {
                c.drawLine(0f,7.7f,0f,10.1f,brush)
                c.rotate(45f)
            }
        }
        if(m>0f) {
            brush.alpha=(m*250).roundToInt()
            c.rotate(-52f)
            disk.reset()
            disk.moveTo(8.6f,3.5f)
            disk.cubicTo(5.4f,11.7f,-7.3f,11.6f,-9f,1.6f)
            disk.cubicTo(-10f,-4.3f,-5.9f,-8.7f,-1.5f,-9.2f)
            disk.cubicTo(-5.1f,-1f,1f,5.6f,8.6f,3.5f)
            disk.close()
            c.drawPath(disk,brush)
        }
        c.restore()
        focusRect.set(dp,dp,width-dp,height-dp)
        focusRing(c,focusRect,width*.5f)
    }
}

internal class RollButton(context:Context):Control(context) {
    var blocked=0f
    var quiet=0f
    var pad=0
    var labelSize=0f
    private val type=Paint(Paint.ANTI_ALIAS_FLAG).apply {
        typeface=Typeface.create("sans-serif",Typeface.BOLD)
        textAlign=Paint.Align.CENTER
    }
    private val bounds=RectF()
    private val path=Path()
    init {
        contentDescription="굴리기"

    }
    var cancelMode=false
        set(value) {
            if(field==value)return
            field=value
            contentDescription=if(value)"계산 취소" else "굴리기"
            invalidate()
        }
    override fun inside(x:Float,y:Float)=x>=pad && x<=width-pad && y>=pad && y<=height-pad
    private fun paintSkin(c:Canvas,w:Palette,down:Float) {
        val p=pad.toFloat()
        bounds.set(p,p,width-p,height-p)
        val rad=bounds.height()/2

        val glow=down
        brush.style=Paint.Style.FILL
        if(w.light>.5f){
            brush.color=if(down>.5f)0xff024b89.toInt() else 0xff0866b6.toInt()
            if(down<.5f)brush.setShadowLayer(12*dp,0f,5*dp,0x4702498c)
            c.drawRoundRect(bounds,rad,rad,brush)
            brush.clearShadowLayer()
            brush.color=if(down>.5f)0xff03538f.toInt() else 0xff086abf.toInt()
            c.drawRoundRect(bounds.left+dp,bounds.top+dp,bounds.right-dp,bounds.bottom-2*dp,rad,rad,brush)
            return
        }
        brush.color=w.bg
        brush.setShadowLayer(16f*dp,-7f*dp,-7f*dp,blend(w.raised,w.bg,down))
        c.drawRoundRect(bounds,rad,rad,brush)
        brush.setShadowLayer(16f*dp,8f*dp,8f*dp,blend(w.shadow,w.bg,down))
        c.drawRoundRect(bounds,rad,rad,brush)
        brush.clearShadowLayer()
        if(glow>.003f) {
            val col=blend(w.accent,Color.TRANSPARENT,1f-glow*.56f)
            brush.setShadowLayer(16*dp,0f,0f,col)
            c.drawRoundRect(bounds,rad,rad,brush)
            brush.clearShadowLayer()
        }
        path.reset()
        path.addRoundRect(bounds,rad,rad,Path.Direction.CW)
        c.save()
        c.clipPath(path)
        brush.style=Paint.Style.STROKE
        brush.strokeWidth=9f*dp
        brush.maskFilter=BlurMaskFilter(5f*dp,BlurMaskFilter.Blur.NORMAL)
        val shade=blend(w.raised,w.shadow,down)
        val bright=blend(w.shadow,w.raised,down)
        brush.color=shade
        c.translate(-2f*dp,-2f*dp)
        c.drawRoundRect(RectF(p-5*dp,p-5*dp,width-p+5*dp,height-p+5*dp).apply {offset(5*dp,5*dp)},rad+5*dp,rad+5*dp,brush)
        c.translate(4f*dp,4f*dp)
        brush.color=bright
        c.drawRoundRect(RectF(p-5*dp,p-5*dp,width-p+5*dp,height-p+5*dp).apply {offset(-5*dp,-5*dp)},rad+5*dp,rad+5*dp,brush)
        brush.maskFilter=null
        brush.style=Paint.Style.FILL
        c.restore()
    }
    override fun performClick():Boolean=super.performClick()
    private val skins=arrayOfNulls<Bitmap>(4)
    private val bitmapPaint=Paint(Paint.ANTI_ALIAS_FLAG or Paint.FILTER_BITMAP_FLAG)
    override fun onSizeChanged(w:Int,h:Int,oldw:Int,oldh:Int) {
        skins.fill(null)
    }
    private fun drawSkin(c:Canvas,index:Int,alpha:Float) {
        if(alpha<=0f)return
        var bitmap=skins[index]
        if(bitmap==null) {
            val factor=min(1f,720f/width)
            bitmap=Bitmap.createBitmap((width*factor).roundToInt(),(height*factor).roundToInt(),Bitmap.Config.ARGB_8888)
            val buffer=Canvas(bitmap)
            buffer.scale(factor,factor)
            paintSkin(buffer,Palette((index/2).toFloat()),(index%2).toFloat())
            skins[index]=bitmap
        }
        bitmapPaint.alpha=(255*alpha).roundToInt()
        c.drawBitmap(bitmap,null,RectF(0f,0f,width.toFloat(),height.toFloat()),bitmapPaint)
    }
    override fun onDraw(c:Canvas) {
        val w=ink
        val rad=(height-2f*pad)/2f
        val p=pad.toFloat()
        bounds.set(p,p,width-p,height-p)
        drawSkin(c,0,1f-w.light)
        drawSkin(c,1,down*(1f-w.light))
        drawSkin(c,2,w.light)
        drawSkin(c,3,down*w.light)
        if(quiet*w.light>.001f){
            brush.style=Paint.Style.FILL
            brush.color=blend(Color.TRANSPARENT,0xff394e68.toInt(),quiet*w.light*.72f)
            c.drawRoundRect(bounds,rad,rad,brush)
        }
        type.textSize=labelSize
        type.color=blend(blend(w.accent,w.quiet,quiet),Color.WHITE,w.light)
        type.alpha=(255*(1f-(.60f-.29f*w.light)*blocked)).roundToInt()
        c.drawText(if(cancelMode)"계산 취소" else "굴리기",width*.5f,height*.5f-(type.ascent()+type.descent())*.5f+down*dp,type)
        focusRing(c,bounds,rad)
    }
}
