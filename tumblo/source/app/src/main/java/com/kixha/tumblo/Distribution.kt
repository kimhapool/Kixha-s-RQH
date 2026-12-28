package com.kixha.tumblo

import android.app.Dialog
import android.content.Context
import android.graphics.*
import android.graphics.drawable.GradientDrawable
import android.view.*
import android.widget.*
import kotlin.math.min

/** Individual faces always have a spoken label even when the row is visually icon-only. */
internal class FaceBadge(context:Context):View(context) {
    var face=1
    var color=Color.WHITE
    private val ink=Paint(Paint.ANTI_ALIAS_FLAG)
    private val bounds=RectF()
    override fun onDraw(c:Canvas) {
        val u=width/30f
        ink.color=color
        ink.style=Paint.Style.STROKE
        ink.strokeWidth=1.5f*u
        bounds.set(u,u,width-u,height-u)
        c.drawRoundRect(bounds,u*7,u*7,ink)
        ink.style=Paint.Style.FILL
        fun pip(x:Int,y:Int)=c.drawCircle((15+x*6.6f)*u,(15+y*6.6f)*u,2.05f*u,ink)
        if(face%2!=0)pip(0,0)
        if(face>=2){pip(-1,-1);pip(1,1)}
        if(face>=4){pip(-1,1);pip(1,-1)}
        if(face==6){pip(-1,0);pip(1,0)}
    }
}

internal class ShareBar(context:Context):View(context) {
    var fraction=0f
    var color=Color.WHITE
    var track=Color.GRAY
    private val ink=Paint(Paint.ANTI_ALIAS_FLAG)
    override fun onDraw(c:Canvas) {
        val h=height.toFloat()
        ink.color=track
        c.drawRoundRect(0f,0f,width.toFloat(),h,h/2,h/2,ink)
        if(fraction>0f){
            ink.color=color
            c.drawRoundRect(0f,0f,(fraction*width).coerceAtLeast(h),h,h/2,h/2,ink)
        }
    }
}

internal fun Table.showBreakdown(p:Palette,result:Breakdown,page:Long,values:List<java.math.BigInteger>):Dialog {
    val dp=resources.displayMetrics.density
    fun d(n:Int)=(n*dp+.5f).toInt()
    val dialog=Dialog(context,if(p.light>.5f)android.R.style.Theme_Material_Light_Dialog_NoActionBar else android.R.style.Theme_Material_Dialog_NoActionBar)
    val card=LinearLayout(context).apply {
        orientation=LinearLayout.VERTICAL
        setPadding(d(22),d(22),d(22),d(14))
        background=GradientDrawable().apply{setColor(p.bg);cornerRadius=d(28).toFloat()}
    }
    fun label(s:String,size:Float,fg:Int,bold:Boolean=false)=TextView(context).apply {
        text=s
        setTextColor(fg)
        textSize=size
        if(bold)typeface=Typeface.create("sans-serif-medium",Typeface.NORMAL)
    }
    val title=label(if(result.sides==SIX)"눈별 횟수" else "결과 상세",22f,p.fg,true)
    if(android.os.Build.VERSION.SDK_INT>=28)title.isAccessibilityHeading=true
    card.addView(title)
    card.addView(label("주사위 "+fmt(result.count)+"개  ·  합계 "+result.formatted,14f,p.secondary),
        LinearLayout.LayoutParams(-1,-2).apply{topMargin=d(5);bottomMargin=d(12)})
    if(result.sides!=SIX){
        card.addView(label(result.sides.printed()+"면 · 최대 눈 "+fmt(result.maximums)+"회",14f,p.secondary))
        card.addView(label("현재 페이지",15f,p.accent,true),LinearLayout.LayoutParams(-1,-2).apply{topMargin=d(15)})
        values.forEachIndexed{i,value->
            card.addView(label(fmt(page*9+i+1)+"번    "+value.printed(),15f,p.fg).apply{
                setTextIsSelectable(true)
                setPadding(0,d(5),0,d(5))
            })
        }
        if(result.count>1)card.addView(label(if(result.grouped)"전체 구간별 횟수" else "전체 눈별 횟수",15f,p.accent,true),
            LinearLayout.LayoutParams(-1,-2).apply{topMargin=d(14)})
    }
    if(result.count>1)result.hits.forEachIndexed { i,n ->
        val tint=if(i==result.hits.lastIndex)p.gold else p.accent
        val row=LinearLayout(context).apply {
            orientation=LinearLayout.HORIZONTAL
            gravity=Gravity.CENTER_VERTICAL
            minimumHeight=d(51)
            importantForAccessibility=View.IMPORTANT_FOR_ACCESSIBILITY_YES
            contentDescription="눈 "+result.range(i)+", "+fmt(n)+"회"
        }
        if(result.sides==SIX)row.addView(FaceBadge(context).apply {face=i+1;color=tint},d(29),d(29))
        val strip=LinearLayout(context).apply {
            orientation=LinearLayout.VERTICAL
            importantForAccessibility=View.IMPORTANT_FOR_ACCESSIBILITY_NO_HIDE_DESCENDANTS
        }
        if(result.sides!=SIX)strip.addView(label(result.range(i),14f,p.secondary))
        val ratio=n.toDouble()/result.count
        val line=LinearLayout(context)
        line.gravity=Gravity.CENTER_VERTICAL
        line.addView(label(fmt(n)+"회",15f,p.fg,true),LinearLayout.LayoutParams(0,-2,1f))
        val percent=if(n>0&&ratio<.0005)"<0.1%" else String.format(java.util.Locale.US,"%.1f%%",ratio*100)
        line.addView(label(percent,13f,p.secondary))
        strip.addView(line)
        strip.addView(ShareBar(context).apply {
            fraction=ratio.toFloat()
            color=tint
            track=blend(p.bg,p.secondary,.21f)
        },LinearLayout.LayoutParams(-1,d(5)).apply{topMargin=d(5)})
        row.addView(strip,LinearLayout.LayoutParams(0,-2,1f).apply{
            leftMargin=if(result.sides==SIX)d(15) else 0;topMargin=d(7);bottomMargin=d(7)
        })
        card.addView(row)
    }
    val close=Button(context, null, android.R.attr.borderlessButtonStyle).apply{
        text="닫기"
        textSize=16f
        minimumHeight=d(48)
        setTextColor(p.accent)
        isSoundEffectsEnabled=false
        setOnClickListener{dialog.dismiss()}
    }
    card.addView(close,LinearLayout.LayoutParams(-1,-2).apply{topMargin=d(12)})
    dialog.setContentView(ScrollView(context).apply{addView(card)})
    dialog.window?.apply{
        setBackgroundDrawable(android.graphics.drawable.ColorDrawable(Color.TRANSPARENT))
        setDimAmount(.5f)
    }
    dialog.setOnDismissListener{this@showBreakdown.requestFocus()}
    dialog.show()
    dialog.window?.setLayout(min(d(388),width-d(32)),WindowManager.LayoutParams.WRAP_CONTENT)
    return dialog
}

internal class ResultLink(context:Context):Control(context) {
    var sixes="0회"
    private val type=Paint(Paint.ANTI_ALIAS_FLAG).apply{
        typeface=Typeface.create("sans-serif-medium",Typeface.NORMAL)
    }
    var label="눈별 횟수"
    var cube=true
    override fun onDraw(c:Canvas){
        val y=height/2f
        val unit=dp*resources.configuration.fontScale.coerceIn(.92f,1.22f)
        type.textSize=14f*unit
        val k=min(1f,(width-8f*dp)/(type.measureText(sixes)+type.measureText(label)+75*unit))
        val u=k*unit
        type.textSize=14f*u
        val sw=type.measureText(sixes)
        val lw=type.measureText(label)
        val total=sw+lw+71*u
        val x=(width-total)/2f
        if(isPressed){
            brush.color=blend(ink.bg,ink.accent,.09f)
            c.drawRoundRect(x-10*dp,y-19*dp,x+total+10*dp,y+19*dp,20*dp,20*dp,brush)
        }
        brush.color=ink.gold
        brush.style=Paint.Style.STROKE
        brush.strokeWidth=1.5f*u
        c.drawRoundRect(x,y-8*u,x+16*u,y+8*u,4*u,4*u,brush)
        brush.style=Paint.Style.FILL
        if(cube)for(i in 0..1)for(j in -1..1)c.drawCircle(x+(5+i*6)*u,y+j*4.5f*u,1.32f*u,brush)
        if(!cube){
            c.drawCircle(x+8*u,y,2*u,brush)
            c.drawCircle(x+4*u,y+4*u,1.45f*u,brush)
            c.drawCircle(x+12*u,y-4*u,1.45f*u,brush)
        }
        val baseline=y-(type.ascent()+type.descent())/2
        type.color=ink.fg
        c.drawText(sixes,x+23*u,baseline,type)
        val bar=x+sw+35*u
        brush.color=blend(ink.secondary,ink.bg,.55f)
        c.drawRect(bar,y-6*u,bar+u,y+6*u,brush)
        type.color=ink.accent
        c.drawText(label,bar+13*u,baseline,type)
        brush.strokeCap=Paint.Cap.ROUND
        brush.strokeWidth=1.7f*u
        brush.color=ink.accent
        val x2=bar+lw+22*u
        c.drawLine(x2,y-4*u,x2+4*u,y,brush)
        c.drawLine(x2,y+4*u,x2+4*u,y,brush)
        focusRect.set(dp,dp,width-dp,height-dp)
        focusRing(c,focusRect,24*dp)
    }
}
