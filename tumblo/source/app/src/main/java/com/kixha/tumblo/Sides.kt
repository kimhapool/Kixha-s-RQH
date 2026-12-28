package com.kixha.tumblo

import android.app.Dialog
import android.content.Context
import android.content.res.ColorStateList
import android.graphics.*
import android.graphics.drawable.*
import android.text.*
import android.text.method.DigitsKeyListener
import android.view.*
import android.view.inputmethod.EditorInfo
import android.widget.*
import java.math.BigInteger
import kotlin.math.*

internal class FaceSelector(context:Context):Control(context){
    var label="6면"
    override fun onDraw(c:Canvas){
        val u=dp
        val y=height/2f
        brush.style=Paint.Style.FILL
        brush.color=blend(ink.bg,ink.accent,if(isPressed).21f else .105f)
        c.drawRoundRect(0f,0f,width.toFloat(),height.toFloat(),y,y,brush)
        brush.color=ink.accent
        brush.typeface=Typeface.create("sans-serif-medium",Typeface.NORMAL)
        brush.textSize=16*u*resources.configuration.fontScale.coerceIn(.92f,1.19f)
        val right=width-18*u
        val measured=brush.measureText(label)
        brush.textSize*=min(1f,(width-u*31)/max(1f,measured))
        c.drawText(label,(width-14*u-brush.measureText(label))/2,y-(brush.ascent()+brush.descent())/2,brush)
        brush.strokeWidth=u*1.75f
        brush.strokeCap=Paint.Cap.ROUND
        c.drawLine(right-3*u,y-u,right,y+2*u,brush)
        c.drawLine(right,y+2*u,right+3*u,y-u,brush)
        focusRect.set(u,u,width-u,height-u)
        focusRing(c,focusRect,y)
    }
}

internal fun Table.chooseSides(p:Palette,current:BigInteger,update:(BigInteger)->Unit):Dialog {
    val dp=resources.displayMetrics.density
    fun d(x:Int)=(x*dp).roundToInt()
    val dialog=Dialog(context,if(p.light>.5f)android.R.style.Theme_Material_Light_Dialog_NoActionBar else android.R.style.Theme_Material_Dialog_NoActionBar)
    val card=LinearLayout(context).apply {
        orientation=LinearLayout.VERTICAL
        background=GradientDrawable().apply{setColor(p.bg);cornerRadius=d(26).toFloat()}
        setPadding(d(20),d(21),d(20),d(12))
    }
    fun label(copy:String,size:Float)=TextView(context).apply{
        textSize=size
        text=copy
        setTextColor(p.fg)
        typeface=Typeface.create("sans-serif-medium",Typeface.NORMAL)
    }
    card.addView(label("주사위 면 수",22f))
    val editor=EditText(context).apply{
        inputType=InputType.TYPE_CLASS_NUMBER
        keyListener=DigitsKeyListener.getInstance("0123456789")
        setSingleLine()
        setTextColor(p.fg)
        textSize=22f
        contentDescription="면 수 직접 입력"
        hint="직접 입력"
        setHintTextColor(p.secondary)
        setText(String.format(java.util.Locale.US,"%d",current))
        setSelectAllOnFocus(true)
        minHeight=d(54)
        backgroundTintList=ColorStateList.valueOf(p.accent)
        imeOptions=EditorInfo.IME_ACTION_DONE
        importantForAutofill=View.IMPORTANT_FOR_AUTOFILL_NO
    }
    val choices=LinkedHashMap<String,TextView>()
    val presets=LinearLayout(context).apply{orientation=LinearLayout.VERTICAL}
    for(group in listOf(listOf(2,4,6,8),listOf(10,12,20,100))){
        val row=LinearLayout(context)
        for(num in group){
            val key=num.toString()
            val chip=label(key+"면",15f)
            chip.gravity=Gravity.CENTER
            chip.isFocusable=true
            chip.maxLines=1
            chip.setHorizontallyScrolling(false)
            val maxText=(17*resources.configuration.fontScale).roundToInt().coerceIn(14,24)
            chip.setAutoSizeTextTypeUniformWithConfiguration(9,maxText,1,android.util.TypedValue.COMPLEX_UNIT_DIP)
            chip.setOnClickListener{editor.setText(key);editor.selectAll()}
            choices[key]=chip
            row.addView(chip,LinearLayout.LayoutParams(0,d(48),1f).apply{setMargins(d(3),d(3),d(3),d(3))})
        }
        presets.addView(row)
    }
    card.addView(presets,LinearLayout.LayoutParams(-1,-2).apply{topMargin=d(14);bottomMargin=d(9)})
    card.addView(editor)
    val note=label("",13f).apply{
        accessibilityLiveRegion=View.ACCESSIBILITY_LIVE_REGION_POLITE
        setPadding(0,d(4),0,d(4))
    }
    card.addView(note)
    fun refresh(){
        val key=editor.text.toString().trimStart('0')
        for((n,chip) in choices){
            val on=n==key
            chip.isSelected=on
            chip.setTextColor(if(on)p.bg else p.fg)
            chip.background=GradientDrawable().apply{
                cornerRadius=d(15).toFloat()
                setColor(if(on)p.accent else blend(p.bg,p.secondary,.13f))
            }
        }
        val invalid=key.isEmpty()||key=="1"
        val large=key.length>3||(key.length==3&&key>"100")
        note.visibility=if(invalid||large)View.VISIBLE else View.GONE
        val copy=if(invalid)"2 이상의 숫자를 입력하세요" else "101면부터는 회전통으로 표시합니다. 결과는 입력한 면 수 전체에서 뽑습니다."
        note.text=copy
        note.setTextColor(if(invalid)blend(0xffffaba2.toInt(),0xffa33123.toInt(),p.light) else p.secondary)
    }
    editor.addTextChangedListener(object:TextWatcher{
        override fun afterTextChanged(s:Editable?)=refresh()
        override fun beforeTextChanged(s:CharSequence?,start:Int,count:Int,after:Int)=Unit
        override fun onTextChanged(s:CharSequence?,start:Int,before:Int,count:Int)=Unit
    })
    refresh()
    fun submit(){
        val value=editor.text.toString().toBigIntegerOrNull()
        if(value==null||value<BigInteger.valueOf(2)){editor.selectAll();return}
        dialog.dismiss()
        update(value)
    }
    editor.setOnEditorActionListener{_,a,_->if(a==EditorInfo.IME_ACTION_DONE){submit();true}else false}
    val actions=LinearLayout(context).apply{gravity=Gravity.END}
    fun action(copy:String,fg:Int,fn:()->Unit){
        val btn=Button(context,null,android.R.attr.borderlessButtonStyle).apply{
            text=copy;setTextColor(fg);textSize=16f;minHeight=d(48);minWidth=d(70)
            setOnClickListener{fn()}
        }
        actions.addView(btn)
    }
    action("취소",p.secondary){dialog.dismiss()}
    action("적용",p.accent){submit()}
    card.addView(actions)
    dialog.setContentView(ScrollView(context).apply{addView(card)})
    dialog.window?.apply{
        setBackgroundDrawable(ColorDrawable(Color.TRANSPARENT))
        setDimAmount(.47f)
        setSoftInputMode(WindowManager.LayoutParams.SOFT_INPUT_STATE_ALWAYS_HIDDEN)
    }
    fun fit(){if(width>d(32))dialog.window?.setLayout(min(d(380),width-d(32)),WindowManager.LayoutParams.WRAP_CONTENT)}
    val resize=View.OnLayoutChangeListener{_,l,_,r,_,pl,_,pr,_->
        if(r-l!=pr-pl && dialog.isShowing)fit()
    }
    addOnLayoutChangeListener(resize)
    dialog.setOnDismissListener{removeOnLayoutChangeListener(resize);requestFocus()}
    dialog.show()
    fit()
    return dialog
}
