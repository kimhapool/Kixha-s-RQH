package com.kixha.tumblo

import android.app.Dialog
import android.content.Context
import android.graphics.*
import android.graphics.drawable.GradientDrawable
import android.text.*
import android.text.method.DigitsKeyListener
import android.view.*
import android.view.inputmethod.EditorInfo
import android.view.inputmethod.InputMethodManager
import android.widget.*
import java.util.Locale
import kotlin.math.*

internal fun fmt(n:Long)="%,d".format(Locale.US,n)

internal class Adjust @JvmOverloads constructor(context:Context, val kind:Int=0):Control(context) {
    var label=""
    init {
        isHapticFeedbackEnabled=false
        setWillNotDraw(false)
    }
    override fun drawableStateChanged() {
        super.drawableStateChanged()
        invalidate()
    }
    override fun onDraw(c:Canvas) {
        val x=width/2f
        val y=height/2f
        val p=ink
        brush.style=Paint.Style.FILL
        if(isPressed){
            brush.color=blend(p.bg,p.accent,.13f)
            c.drawRoundRect(dp*4,dp*4,width-dp*4,height-dp*4,22*dp,22*dp,brush)
        }
        brush.color=if(isEnabled) {
            if(abs(kind)==1)blend(p.fg,p.accent,p.light) else p.fg
        } else blend(p.fg,p.bg,.69f)
        if(kind==0){
            brush.typeface=Typeface.create("sans-serif-medium",Typeface.NORMAL)
            brush.textAlign=Paint.Align.CENTER
            brush.textSize=16*dp*resources.configuration.fontScale.coerceIn(.92f,1.24f)
            if(brush.measureText(label)>width-12*dp) brush.textSize*=(width-12*dp)/brush.measureText(label)
            c.drawText(label,x,y-(brush.ascent()+brush.descent())/2,brush)
        } else {
            brush.strokeWidth=dp*1.95f
            brush.strokeCap=Paint.Cap.ROUND
            val l=dp*7f
            if(abs(kind)==1){
                c.drawLine(x-l,y,x+l,y,brush)
                if(kind==1)c.drawLine(x,y-l,x,y+l,brush)
            }else{
                val side=if(kind>0)1f else -1f
                c.drawLine(x-side*2.5f*dp,y-l*.83f,x+side*3f*dp,y,brush)
                c.drawLine(x+side*3f*dp,y,x-side*2.5f*dp,y+l*.83f,brush)
            }
        }
        focusRect.set(dp,dp,width-dp,height-dp)
        focusRing(c,focusRect,24*dp)
    }
}

internal fun Table.chooseValue(host:MainActivity, p:Palette, title:String, initial:Long, max:Long,
                               picked:(Long)->Unit):Dialog {
    val dp=resources.displayMetrics.density
    fun d(v:Int)=(v*dp).roundToInt()
    val dialog=Dialog(host,if(p.light>.5f)android.R.style.Theme_Material_Light_Dialog_NoActionBar else android.R.style.Theme_Material_Dialog_NoActionBar)
    val panel=LinearLayout(host).apply{
        orientation=LinearLayout.VERTICAL
        setPadding(d(24),d(22),d(24),d(14))
        background=GradientDrawable().apply{setColor(p.bg);cornerRadius=d(28).toFloat()}
    }
    val heading=TextView(host).apply{
        text=title
        textSize=20f
        typeface=Typeface.DEFAULT_BOLD
        setTextColor(p.fg)
    }
    panel.addView(heading)
    val editor=EditText(host).apply{
        contentDescription=title
        setText(String.format(Locale.US,"%d",initial))
        inputType=InputType.TYPE_CLASS_NUMBER
        keyListener=DigitsKeyListener.getInstance("0123456789")
        setTextColor(p.fg)
        setSingleLine()
        textSize=24f
        gravity=Gravity.CENTER_VERTICAL
        backgroundTintList=android.content.res.ColorStateList.valueOf(p.accent)
        setSelectAllOnFocus(true)
        imeOptions=EditorInfo.IME_ACTION_DONE
        importantForAutofill=View.IMPORTANT_FOR_AUTOFILL_NO
    }
    panel.addView(editor, LinearLayout.LayoutParams(-1,-2).apply {topMargin=d(12)})
    val failure=TextView(host).apply {
        setTextColor(blend(0xffffa7a1.toInt(),0xffae2b20.toInt(),p.light))
        textSize=14f
        setPadding(0,d(6),0,d(4))
        accessibilityLiveRegion=View.ACCESSIBILITY_LIVE_REGION_POLITE
        visibility=View.GONE
    }
    panel.addView(failure)
    editor.addTextChangedListener(object:TextWatcher {
        override fun onTextChanged(s:CharSequence?,start:Int,before:Int,count:Int){
            failure.visibility=View.GONE
        }
        override fun beforeTextChanged(s:CharSequence?,start:Int,count:Int,after:Int)=Unit
        override fun afterTextChanged(s:Editable?)=Unit
    })
    if(max==Long.MAX_VALUE && title=="주사위 개수") {
        val warning=TextView(host).apply {
            setTextColor(p.secondary)
            textSize=14f
            setPadding(0,d(6),0,d(4))
            accessibilityLiveRegion=View.ACCESSIBILITY_LIVE_REGION_POLITE
        }
        panel.addView(warning)
        fun warn(){
            val count=editor.text.toString().toLongOrNull()?:0
            warning.visibility=if(count>ASYNC_THRESHOLD) View.VISIBLE else View.GONE
            val copy=if(count>=100_000_000L)"계산이 오래 걸릴 수 있어요.\n진행 중에 취소할 수 있습니다."
            else "9개씩 표시합니다.\n합계 계산 중에 취소할 수 있어요."
            if(warning.text!=copy)warning.text=copy
        }
        warn()
        editor.addTextChangedListener(object:TextWatcher{
            override fun onTextChanged(s:CharSequence?,start:Int,before:Int,count:Int)=warn()
            override fun beforeTextChanged(s:CharSequence?,start:Int,count:Int,after:Int)=Unit
            override fun afterTextChanged(s:Editable?)=Unit
        })
    }
    val actions=LinearLayout(host).apply{gravity=Gravity.END}
    val ok=TextView(host)
    fun submit(){
        val n=editor.text.toString().toLongOrNull()
        if(n==null||n<1||n>max) {
            val reason=when {
                editor.text.isEmpty() -> "숫자를 입력하세요"
                n!=null && n<1 -> "1 이상 입력하세요"
                else -> "최대 "+fmt(max)+"까지 입력하세요"
            }
            failure.text=reason
            failure.visibility=View.VISIBLE
            editor.selectAll()
            return
        }
        dialog.dismiss()
        picked(n)
    }
    fun action(v:TextView,s:String,color:Int,fn:()->Unit){
        v.text=s
        v.gravity=Gravity.CENTER
        v.setTextColor(color)
        v.textSize=16f
        v.typeface=Typeface.DEFAULT_BOLD
        v.isSoundEffectsEnabled=false
        v.isFocusable=true
        v.background=android.graphics.drawable.RippleDrawable(android.content.res.ColorStateList.valueOf(blend(p.bg,p.fg,.14f)),null,GradientDrawable().apply{setColor(Color.WHITE);cornerRadius=d(18).toFloat()})
        v.setOnClickListener{fn()}
        v.minHeight=d(48)
        v.minWidth=d(74)
        actions.addView(v)
    }
    action(TextView(host),"취소",p.secondary){dialog.dismiss()}
    action(ok,"확인",p.accent){submit()}
    panel.addView(actions,LinearLayout.LayoutParams(-1,-2).apply {topMargin=d(10)})
    editor.setOnEditorActionListener { _,a,_-> if(a==EditorInfo.IME_ACTION_DONE){submit();true}else false }
    dialog.setContentView(ScrollView(host).apply {addView(panel)})
    dialog.window?.apply {
        setBackgroundDrawable(android.graphics.drawable.ColorDrawable(Color.TRANSPARENT))
        setSoftInputMode(WindowManager.LayoutParams.SOFT_INPUT_STATE_ALWAYS_VISIBLE)
        setDimAmount(.45f)
    }
    dialog.setOnDismissListener{ this@chooseValue.requestFocus() }
    dialog.show()
    dialog.window?.setLayout(min(d(360),width-d(32)),WindowManager.LayoutParams.WRAP_CONTENT)
    editor.requestFocus()
    editor.selectAll()
    editor.post {host.getSystemService(InputMethodManager::class.java)?.showSoftInput(editor,0)}
    return dialog
}
