package com.kixha.tumblo

import android.app.Dialog
import android.content.Context
import android.content.res.ColorStateList
import android.graphics.*
import android.graphics.drawable.ColorDrawable
import android.graphics.drawable.GradientDrawable
import android.os.Build
import android.view.*
import android.widget.*
import kotlin.math.*

internal class SettingsButton(context:Context):Control(context) {
    private val gear=Path().apply {
        for(i in 0 until 8) {
            fun point(angle:Double, radius:Float){
                val a=Math.toRadians(i*45.0+angle)
                val x=cos(a).toFloat()*radius
                val y=sin(a).toFloat()*radius
                if(isEmpty)moveTo(x,y) else lineTo(x,y)
            }
            point(-16.0,8f)
            point(-10.0,10.2f)
            point(10.0,10.2f)
            point(16.0,8f)
        }
        close()
    }
    init { contentDescription="설정" }
    override fun onDraw(c:Canvas) {
        c.save()
        c.translate(width*.5f,height*.5f)
        val u=if(isPressed)dp*.9f else dp
        c.scale(u,u)
        brush.style=Paint.Style.FILL
        brush.color=blend(ink.bg,ink.accent,if(isPressed).18f else .085f*ink.light)
        c.drawCircle(0f,0f,19f,brush)
        brush.color=blend(ink.fg,ink.accent,ink.light)
        brush.style=Paint.Style.STROKE
        brush.strokeWidth=1.65f
        brush.strokeJoin=Paint.Join.ROUND
        c.drawPath(gear,brush)
        c.drawCircle(0f,0f,3.2f,brush)
        c.restore()
        focusRect.set(dp,dp,width-dp,height-dp)
        focusRing(c,focusRect,width*.5f)
    }
}

internal fun Table.showSettings(light:Boolean, shakeEnabled:Boolean?, changeTheme:()->Unit, changeShake:()->Unit):Dialog {
    val density=resources.displayMetrics.density
    fun d(v:Int)=(density*v).roundToInt()
    val dialog=Dialog(context,if(light)android.R.style.Theme_Material_Light_Dialog_NoActionBar
        else android.R.style.Theme_Material_Dialog_NoActionBar)
    val panel=GradientDrawable().apply{cornerRadius=d(26).toFloat()}
    val card=LinearLayout(context).apply{
        orientation=LinearLayout.VERTICAL
        setPadding(d(24),d(13),d(24),d(24))
        background=panel
    }
    fun label(copy:String,size:Float,bold:Boolean=false)=TextView(context).apply {
        text=copy
        textSize=size
        if(bold)typeface=Typeface.DEFAULT_BOLD
        if(bold && Build.VERSION.SDK_INT>=28)isAccessibilityHeading=true
    }
    val heading=label("설정",22f,true)
    val close=Button(context,null,android.R.attr.borderlessButtonStyle).apply {
        text="닫기"
        textSize=16f
        minWidth=d(56)
        minHeight=d(48)
        isSoundEffectsEnabled=false
        setOnClickListener{dialog.dismiss()}
    }
    val header=LinearLayout(context).apply{
        gravity=Gravity.CENTER_VERTICAL
        addView(heading,LinearLayout.LayoutParams(0,-2,1f))
        addView(close,LinearLayout.LayoutParams(-2,-2).apply{rightMargin=-d(10)})
    }
    card.addView(header)
    fun option(copy:String,enabled:Boolean)=Switch(context).apply {
        text=copy
        textSize=16f
        isChecked=enabled
        minHeight=d(54)
        switchPadding=d(12)
        isSoundEffectsEnabled=false
        card.addView(this,LinearLayout.LayoutParams(-1,-2))
    }
    val white=option("화이트 테마",light)
    val motion=shakeEnabled?.let{option("흔들어서 굴리기",it)}
    val rule=View(context)
    card.addView(rule,LinearLayout.LayoutParams(-1,max(1,d(1))).apply{
        topMargin=d(13);bottomMargin=d(19)
    })
    val badge=FaceBadge(context).apply {
        face=5
        importantForAccessibility=View.IMPORTANT_FOR_ACCESSIBILITY_NO
    }
    val credits=label("크레딧",15f,true)
    val byline=label("Powered By Kixha's R.Q.H",15f)
    val attribution=LinearLayout(context).apply{
        orientation=LinearLayout.VERTICAL
        addView(credits)
        addView(byline,LinearLayout.LayoutParams(-1,-2).apply{topMargin=d(4)})
    }
    card.addView(LinearLayout(context).apply{
        gravity=Gravity.CENTER_VERTICAL
        addView(badge,d(34),d(34))
        addView(attribution,LinearLayout.LayoutParams(0,-2,1f).apply{leftMargin=d(15)})
    })
    fun colors(){
        val p=Palette(if(white.isChecked)1f else 0f)
        panel.setColor(p.bg)
        heading.setTextColor(p.fg)
        close.setTextColor(p.accent)
        credits.setTextColor(p.fg)
        byline.setTextColor(p.secondary)
        badge.color=p.accent
        badge.invalidate()
        rule.setBackgroundColor(blend(p.bg,p.secondary,.22f))
        val states=arrayOf(intArrayOf(android.R.attr.state_checked),intArrayOf())
        for(item in listOfNotNull(white,motion)){
            item.setTextColor(p.fg)
            item.thumbTintList=ColorStateList(states,intArrayOf(p.accent,p.secondary))
            item.trackTintList=ColorStateList(states,intArrayOf(
                blend(p.bg,p.accent,.38f),blend(p.bg,p.secondary,.27f)))
        }
    }
    colors()
    white.setOnCheckedChangeListener { _,_->changeTheme();colors() }
    motion?.setOnCheckedChangeListener { _,_->changeShake() }
    dialog.setContentView(ScrollView(context).apply{addView(card)})
    dialog.window?.apply {
        setBackgroundDrawable(ColorDrawable(Color.TRANSPARENT))
        setDimAmount(.47f)
    }
    fun fitWindow() {
        val available=width-paddingLeft-paddingRight
        if(available>d(32))dialog.window?.setLayout(min(d(376),available-d(32)),WindowManager.LayoutParams.WRAP_CONTENT)
    }
    val resize=View.OnLayoutChangeListener { _,l,_,r,_,oldL,_,oldR,_ ->
        if(r-l!=oldR-oldL && dialog.isShowing)fitWindow()
    }
    addOnLayoutChangeListener(resize)
    dialog.setOnDismissListener{
        removeOnLayoutChangeListener(resize)
        requestFocus()
    }
    dialog.show()
    fitWindow()
    return dialog
}
