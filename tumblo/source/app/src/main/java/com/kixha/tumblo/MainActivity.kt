package com.kixha.tumblo

import android.animation.ValueAnimator
import android.app.Activity
import android.content.Context
import android.content.res.Configuration
import android.graphics.*
import android.os.*
import android.util.TypedValue
import android.view.*
import android.widget.TextView
import kotlin.math.*
import java.math.BigInteger

@Suppress("DEPRECATION")
class MainActivity : Activity() {
    private lateinit var page: Table
    override fun onCreate(state:Bundle?) {
        super.onCreate(state)
        if(Build.VERSION.SDK_INT>=30) window.setDecorFitsSystemWindows(false)
        else window.decorView.systemUiVisibility=View.SYSTEM_UI_FLAG_LAYOUT_STABLE or
            View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION or View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN
        if(Build.VERSION.SDK_INT>=29) window.isNavigationBarContrastEnforced=false
        if(Build.VERSION.SDK_INT>=28) window.attributes=window.attributes.apply {
            layoutInDisplayCutoutMode=WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES
        }
        window.statusBarColor=Color.TRANSPARENT
        window.navigationBarColor=Color.TRANSPARENT
        page=Table(this,state)
        setContentView(page)
        page.requestApplyInsets()
    }
    fun bars(light:Boolean) {
        if(Build.VERSION.SDK_INT>=30) {
            val flags=WindowInsetsController.APPEARANCE_LIGHT_STATUS_BARS or WindowInsetsController.APPEARANCE_LIGHT_NAVIGATION_BARS
            window.insetsController?.setSystemBarsAppearance(if(light) flags else 0,flags)
        } else {
            val old=window.decorView.systemUiVisibility
            val flags=View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR or View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR
            window.decorView.systemUiVisibility=if(light) old or flags else old and flags.inv()
        }
    }
    override fun onResume(){super.onResume(); page.resume()}
    override fun onPause(){page.pause(); super.onPause()}
    override fun onSaveInstanceState(b:Bundle){page.save(b);super.onSaveInstanceState(b)}
    override fun onConfigurationChanged(c:Configuration){super.onConfigurationChanged(c);page.requestLayout();page.requestApplyInsets()}
}

internal class Fade(var value:Float) {
    private var from=value
    var target=value
        private set
    var begin=0L
    private var duration=0
    fun to(next:Float,ms:Int) {
        from=value
        target=next
        begin=SystemClock.uptimeMillis()
        duration=if(ValueAnimator.areAnimatorsEnabled())ms else 0
        if(duration==0)value=target
    }
    fun update(now:Long):Boolean {
        if(value==target)return false
        val t=if(duration==0)1f else (now-begin).toFloat()/duration
        value=if(t>=1)target else from+(target-from)*ease(t)
        return value!=target
    }
}

@Suppress("DEPRECATION")
internal class Table @JvmOverloads constructor(context:Context, state:Bundle?=null):ViewGroup(context) {
    private val host=context as MainActivity
    private val dp=resources.displayMetrics.density
    private fun d(v:Float)=(v*dp).roundToInt()
    private fun sp(v:Float)=TypedValue.applyDimension(TypedValue.COMPLEX_UNIT_SP,v,resources.displayMetrics)
    private val prefs=host.getSharedPreferences("display",Context.MODE_PRIVATE)
    private val theme=Fade(if(prefs.getBoolean("light",false))1f else 0f)
    private val diePush=Fade(0f)
    private val rollPush=Fade(0f)
    private val switchPush=Fade(0f)
    private val entropy=java.security.SecureRandom()
    private var sides=prefs.getString("sides",null)?.toBigIntegerOrNull()?.takeIf{it>=BigInteger.valueOf(2)}?:SIX
    private var solid=Solid(sides)
    private var count=prefs.getLong("count",1L).coerceAtLeast(1L)
    private var page=state?.getLong("page")?.coerceIn(0,(count-1)/9)?:0L
    private var batch=state?.takeIf{it.containsKey("seed")}?.let{Batch(count,it.getLong("seed"),sides,it.getLong("simPage",-1L),it.getStringArray("landings")?.map(::BigInteger)?:emptyList())}
    private var summary:Breakdown?=state?.getLongArray("hits")?.let{Breakdown(it,sides,BigInteger(state.getString("total")!!),state.getLong("max"))}
    private val sum get()=summary?.formatted
    private var processed=0L
    private var progress="0%"
    private val calculating get()=batch!=null&&summary==null
    private var wasCancelled=false
    private var abort=java.util.concurrent.atomic.AtomicBoolean(false)

    private val length get()=min(9L,count-page*9).toInt()
    private var poses=solid.rest(List(length){BigInteger.ZERO})
    private var toss:Tray?=null
    private var start=0L
    private var landed=-5000L
    private var previous=false
    private var previousGold=false
    private var ready=true
    private var scheduled=false
    private var lightBars:Boolean?=null
    private var dialog:android.app.Dialog?=null
    private val surface=DieView(host)
    private val facets=FacetedView(host)
    private val selector=FaceSelector(host)
    private val die=Control(host)
    private val button=RollButton(host)
    private val toggle=ThemeSwitch(host)
    private val settings=SettingsButton(host)
    private val shake=ShakeSwitch(host).apply { checked=prefs.getBoolean("shake",true) }
    private val sensor:ShakeInput=ShakeInput(host) {
        if(ready && shake.checked && hasWindowFocus() && dialog?.isShowing!=true &&
            !calculating && toss==null && !die.isPressed && !button.isPressed && !shake.isPressed && !toggle.isPressed && !settings.isPressed && !selector.isPressed &&
            controls.none{it.isPressed})roll(true)
    }
    private val minus=Adjust(host,-1)
    private val plus=Adjust(host,1)
    private val qty=Adjust(host,0)
    private val back=Adjust(host,-2)
    private val next=Adjust(host,2)
    private val range=Adjust(host,0)
    private val controls=listOf(minus,qty,plus,back,range,next)
    private fun text(s:String,face:Typeface)=TextView(host).apply {
        text=s
        typeface=face
        gravity=Gravity.CENTER
        includeFontPadding=false
        isSingleLine=true
        importantForAccessibility=IMPORTANT_FOR_ACCESSIBILITY_NO
    }
    private val title=text("DICE",Typeface.create("sans-serif-medium",Typeface.NORMAL)).apply {
        letterSpacing=.20f
        importantForAccessibility=IMPORTANT_FOR_ACCESSIBILITY_YES
        if(Build.VERSION.SDK_INT>=28)isAccessibilityHeading=true
    }
    private val number=text("-",Typeface.DEFAULT_BOLD).apply {fontFeatureSettings="tnum"}
    private val hint=text("버튼이나 주사위를 눌러 굴리세요",Typeface.DEFAULT).apply {
        isSingleLine=false
        maxLines=2

    }
    private val details=ResultLink(host).apply{visibility=GONE}
    private val meter=ShareBar(host).apply{visibility=GONE}
    private val tally=text("합계",Typeface.create("sans-serif-medium",Typeface.NORMAL))
    private var pad=Rect()
    private var span=3.45f
    private var lastFixed=0
    private var lastButton=Float.NaN
    private var lastInk=Float.NaN
    private var lastSwitch=Float.NaN
    private var lastDie:Scene?=null
    private var cap=0f
    private var available=0f
    private val tick=Runnable { scheduled=false; paintFrame() }
    private val draw=Paint(Paint.ANTI_ALIAS_FLAG)
    init {
        isFocusableInTouchMode=true
        isFocusable=true
        setDefaultFocusHighlightEnabled(false)
        clipChildren=false
        setWillNotDraw(false)
        setBackgroundColor(Palette(theme.value).bg)
        (listOf(surface,facets,selector,title,die,tally,number,hint,details,meter,button,toggle,shake,settings)+controls).forEach {addView(it)}
        shake.visibility=if(sensor.supported)VISIBLE else GONE
        fun changeShake() {
            shake.checked=!shake.checked
            prefs.edit().putBoolean("shake",shake.checked).apply()
            syncSensor()
            requestLayout()
        }
        fun changeTheme() {
            val to=1f-theme.target
            prefs.edit().putBoolean("light",to>0f).apply()
            theme.to(to,245)
            describe()
            refresh()
        }
        shake.setOnClickListener { changeShake() }
        toggle.setOnClickListener { changeTheme() }
        settings.setOnClickListener {
            dialog=showSettings(theme.target>0f,if(sensor.supported)shake.checked else null,
                ::changeTheme,::changeShake)
        }
        for((v,f) in listOf(die to diePush,button to rollPush,toggle to switchPush)) {
            v.pressedChanged={pressed->
                f.to(if(pressed)1f else 0f,if(pressed)85 else 120)
                refresh()
            }
        }
        button.setOnClickListener { if(calculating)cancelBatch() else roll(false) }
        details.setOnClickListener {
            summary?.let { dialog=showBreakdown(Palette(theme.value),it,page,poses.map{shot->shot.value}) }
        }
        die.setOnClickListener { roll(true) }
        die.onSwipe={ delta->if(count>9&&toss==null)showPage(page+delta) }
        die.canSwipe={count>9&&toss==null}
        minus.contentDescription="주사위 한 개 줄이기"
        plus.contentDescription="주사위 한 개 늘리기"
        back.contentDescription="이전 주사위 보기"
        next.contentDescription="다음 주사위 보기"
        minus.setOnClickListener { if(count>1) change(count-1) }
        plus.setOnClickListener { if(count<Long.MAX_VALUE) change(count+1) }
        selector.setOnClickListener {
            dialog=chooseSides(Palette(theme.target),sides){n->
                if(n!=sides && toss==null){
                    sides=n
                    solid=Solid(n)
                    prefs.edit().putString("sides",n.toString()).apply()
                    change(count,true)
                }
            }
        }
        qty.setOnClickListener {
            dialog=chooseValue(host,Palette(theme.value),"주사위 개수",count,Long.MAX_VALUE){change(it)}
        }
        next.setOnClickListener {showPage(page+1)}
        back.setOnClickListener {showPage(page-1)}
        range.setOnClickListener {
            dialog=chooseValue(host,Palette(theme.value),"주사위 번호로 이동",page*9+1,count){showPage((it-1)/9)}
        }
        setOnApplyWindowInsetsListener { _,insets->
            val r=if(Build.VERSION.SDK_INT>=30){
                val a=insets.getInsetsIgnoringVisibility(WindowInsets.Type.systemBars() or WindowInsets.Type.displayCutout())
                Rect(a.left,a.top,a.right,a.bottom)
            } else Rect(insets.systemWindowInsetLeft,insets.systemWindowInsetTop,insets.systemWindowInsetRight,insets.systemWindowInsetBottom)
            if(pad!=r){pad=r;requestLayout()}
            insets
        }
        recover()
    }
    private fun change(n:Long,reset:Boolean=false){
        if((!reset && n==count)||toss!=null)return
        abort.set(true)
        count=n
        page=0L
        prefs.edit().putLong("count",n).apply()
        batch=null
        summary=null
        wasCancelled=false
        recover()
    }
    private fun showPage(newPage:Long) {
        if(toss!=null||newPage !in 0..(count-1)/9)return
        page=newPage
        recover()
    }
    private fun recover(){
        poses=solid.rest(batch?.faces(page)?:List(length){BigInteger.ZERO})
        surface.visibility=if(solid.cube)VISIBLE else GONE
        facets.visibility=if(solid.cube)GONE else VISIBLE
        lastDie=null
        landed=-5000L
        describe()
        requestLayout()
        refresh()
    }
    private fun describe(){
        toggle.contentDescription=if(theme.target==0f)"화이트 테마로 전환" else "다크 테마로 전환"
        val first=page*9+1
        val last=page*9+length
        val text=fmt(count)
        val active=toss==null
        selector.isEnabled=active
        selector.label=sides.short(6)+"면"
        selector.contentDescription="주사위 "+sides.printed()+"면, 면 수 변경"
        selector.invalidate()
        qty.label=if(text.length<=12)text+"개" else text.take(3)+"…"+text.takeLast(3)+"개"
        qty.contentDescription="주사위 "+text+"개, 개수 직접 입력"
        range.label=when {first==last -> fmt(first)+"번"; last<100000000L -> fmt(first)+" – "+fmt(last); else -> fmt(first)+"번부터"}
        range.contentDescription=fmt(first)+"번부터 "+fmt(last)+"번, 번호로 이동"
        back.isEnabled=active&&page>0
        next.isEnabled=active&&page<(count-1)/9
        qty.isEnabled=active
        range.isEnabled=active
        plus.isEnabled=active&&count<Long.MAX_VALUE
        minus.isEnabled=active&&count>1
        for(v in listOf(back,range,next))v.visibility=if(count>9)VISIBLE else GONE
        tally.visibility=if(count>1)VISIBLE else GONE
        die.isEnabled=active&&!calculating
        button.cancelMode=calculating
        button.isEnabled=active||calculating
        tally.text=when{
            calculating -> "합계 계산 중"
            !active -> "굴리는 중"
            wasCancelled -> "계산 취소됨"
            batch==null -> "굴리기 전"
            else -> "합계"
        }
        val showDetails=active && summary!=null && (count>1 || sides>HUNDRED)
        val showProgress=calculating
        details.visibility=if(showDetails)VISIBLE else GONE
        hint.visibility=if(showDetails||showProgress||!active)INVISIBLE else VISIBLE
        meter.visibility=if(showProgress)VISIBLE else GONE
        if(showDetails){
            val high=fmt(summary!!.maximums)
            details.cube=solid.cube
            details.sixes=if(solid.cube)high+"회" else if(count==1L)"D"+sides.short(6) else "최대 눈 "+high+"회"
            details.label=if(solid.cube)"눈별 횟수" else "결과 상세"
            details.contentDescription="최대 눈이 나온 횟수 "+high+"회, 전체 결과 상세 보기"
            details.invalidate()
        }
        val values=if(batch!=null)poses.joinToString(", "){it.value.toString()} else null
        die.contentDescription=when {
            calculating -> "합계 계산 중 "+progress
            !active -> "주사위 굴리는 중"
            batch==null -> "첫 굴림 전, 주사위 "+text+"개 굴리기"
            count==1L -> "주사위 결과 "+values+", 다시 굴리기"
            else -> "합계 "+(sum?:progress)+", "+first+"번부터 "+values+", 다시 굴리기"
        }
        controls.forEach{it.invalidate()}
    }
    private fun cancelBatch() {
        if(!calculating)return
        abort.set(true)
        toss=null
        batch=null
        summary=null
        wasCancelled=true
        processed=0
        die.isEnabled=true
        button.isEnabled=true
        recover()
        die.announceForAccessibility("계산을 취소했습니다")
    }
    private fun beginSum(){
        val current=batch?:return
        if(summary!=null)return
        abort.set(true)
        val token=java.util.concurrent.atomic.AtomicBoolean(false)
        abort=token
        if((count<=ASYNC_THRESHOLD && sides.bitLength()<=384) || count<=9){summary=current.aggregate(token){};return}
        if(!ready)return
        kotlin.concurrent.thread(name="Tumblo tally",isDaemon=true){
            android.os.Process.setThreadPriority(android.os.Process.THREAD_PRIORITY_BACKGROUND)
            val result=current.aggregate(token){done->post{
                if(!token.get() && batch===current){
                    processed=done
                    progress=(done.toDouble()*100/count).toInt().coerceIn(0,99).toString()+"%"
                    describe()
                    refresh()
                }
            }}
            if(result!=null)post{
                if(!token.get() && batch===current){
                    summary=result
                    describe()
                    refresh()
                    if(toss==null)die.announceForAccessibility("주사위 합계 "+result.formatted)
                }
            }
        }
    }
    private fun roll(byDie:Boolean) {
        if(!ready||toss!=null||calculating)return
        previous=batch!=null
        previousGold=previous&&poses.any {it.value==sides}
        start=SystemClock.uptimeMillis()
        batch=null
        summary=null
        wasCancelled=false
        progress="0%"
        processed=0L
        toss=Tray(solid,poses,entropy.nextLong(),entropy)
        die.isEnabled=false
        button.isEnabled=calculating
        val fx=if(byDie)diePush else rollPush
        if(fx.value<.85f)fx.value=.85f
        fx.to(0f,128)
        describe()
        if(!ValueAnimator.areAnimatorsEnabled())settle(start,true)
        paintFrame()
    }
    private fun settle(now:Long,notify:Boolean) {
        val tray=toss?:return
        poses=tray.sample(DURATION)
        batch=Batch(count,tray.seed,sides,page,poses.map{it.value})
        toss=null
        beginSum()
        landed=if(notify&&ValueAnimator.areAnimatorsEnabled())now else now-1200
        button.isEnabled=true
        die.isEnabled=true
        describe()
        if(notify){
            performHapticFeedback(if(Build.VERSION.SDK_INT>=30)HapticFeedbackConstants.CONFIRM else HapticFeedbackConstants.KEYBOARD_TAP)
            if(sum!=null)die.announceForAccessibility((if(count==1L)"주사위 결과 " else "주사위 합계 ")+sum)
        }
    }
    private fun refresh(){
        if(!scheduled&&ready){scheduled=true;postOnAnimation(tick)}
    }
    private fun paintFrame(){
        val now=SystemClock.uptimeMillis()
        var moving=theme.update(now)
        moving=rollPush.update(now) or diePush.update(now) or switchPush.update(now) or moving
        val light=theme.value
        val colors=Palette(light)
        if(lightBars!=(light>.55f)){
            lightBars=light>.55f
            host.bars(lightBars!!)
        }
        if(lastInk!=light){
            setBackgroundColor(colors.bg)
            title.setTextColor(blend(colors.secondary,colors.fg,light))
            hint.setTextColor(colors.secondary)
            tally.setTextColor(colors.secondary)
            details.ink=colors
            details.invalidate()
            meter.color=colors.accent
            meter.track=blend(colors.bg,colors.secondary,.22f)
            meter.invalidate()
            selector.ink=colors
            selector.invalidate()
            settings.ink=colors
            settings.invalidate()
            shake.ink=colors
            shake.invalidate()
            die.ink=colors
            controls.forEach{it.ink=colors;it.invalidate()}
            invalidate()
            lastInk=light
        }
        val dt=(now-start).toFloat()
        val duration=DURATION
        if(toss!=null&&(dt>=duration||!ValueAnimator.areAnimatorsEnabled()))settle(now,true)
        val act=toss
        val elapsed=(now-landed).toFloat()
        val arrive=if(act==null)step(elapsed,0f,200f) else 1f-step(dt,0f,83f)
        val hasSix=poses.any{it.value==sides}
        val amber=if(act!=null){if(previousGold)1f-step(dt,0f,70f) else 0f}
            else if(hasSix)step(elapsed,0f,92f) else 0f
        val halo=if(hasSix&&act==null)step(elapsed,0f,95f)*(1f-step(elapsed,112f,600f)) else 0f
        val idle=if(act!=null&&!previous)1f-step(dt,0f,70f) else if(batch==null)1f else 0f
        val shots=act?.sample(dt)?:poses
        val value=if(batch==null)"-" else summary?.let{if(it.formatted.length>22)it.total.short(16) else it.formatted}?:progress
        if(calculating){
            meter.fraction=(processed.toDouble()/count).toFloat()
            meter.invalidate()
        }
        if((act==null||calculating)&&number.text.toString()!=value){
            number.text=value
            resizeResult()
        }
        number.setTextColor(blend(colors.fg,colors.gold,if(count==1L)amber else 0f))
        number.alpha=if(calculating)1f else arrive
        number.scaleX=.8f+.2f*arrive
        number.scaleY=number.scaleX
        val scene=Scene(shots,light,colors.bg,idle,amber,halo,diePush.value,span)
        if(lastDie!=scene){
            if(solid.cube)surface.present(scene) else facets.present(solid,scene)
            lastDie=scene
        }
        val blocked=if(calculating)0f else if(act==null)step(100f-elapsed,0f,100f) else step(dt,0f,90f)
        val amount=light+rollPush.value*3f+blocked*5f+halo*7f
        if(amount!=lastButton){
            button.ink=colors
            button.down=rollPush.value
            button.blocked=blocked
            button.quiet=halo
            button.invalidate()
            lastButton=amount
        }
        if(lastSwitch!=switchPush.value+light*2){
            toggle.ink=colors
            toggle.down=switchPush.value
            toggle.invalidate()
            lastSwitch=switchPush.value+light*2
        }
        if(moving||act!=null||elapsed<(if(hasSix)640 else 230))refresh()
    }
    private fun resizeResult(){
        if(available<=0f)return
        val p=Paint(number.paint)
        p.textSize=if(calculating)cap*.76f else cap
        val width=p.measureText(number.text.toString())
        val px=p.textSize*min(1f,available/width.coerceAtLeast(1f))
        if(abs(px-number.textSize)>.1f)number.setTextSize(TypedValue.COMPLEX_UNIT_PX,px)
    }
    fun save(b:Bundle){
        batch?.let {
            b.putLong("seed",it.seed)
            b.putLong("simPage",it.physicalPage)
            b.putStringArray("landings",it.physical.map{n->n.toString()}.toTypedArray())
        }
        summary?.let{
            b.putLongArray("hits",it.hits)
            b.putString("total",it.total.toString())
            b.putLong("max",it.maximums)
        }
        b.putLong("page",page)
    }
    private fun syncSensor(){
        sensor.listen(ready && hasWindowFocus() && shake.checked)
    }
    override fun onWindowFocusChanged(hasWindowFocus:Boolean){
        super.onWindowFocusChanged(hasWindowFocus)
        syncSensor()
    }
    fun pause(){
        sensor.listen(false)
        ready=false
        abort.set(true)
        removeCallbacks(tick)
        scheduled=false
        settle(SystemClock.uptimeMillis(),false)
        surface.onPause()
    }
    override fun onDetachedFromWindow() {
        sensor.listen(false)
        dialog?.dismiss()
        abort.set(true)
        super.onDetachedFromWindow()
    }
    fun resume(){
        ready=true
        syncSensor()
        surface.onResume()
        if(calculating)beginSum()
        lastDie=null
        paintFrame()
    }
    override fun onMeasure(w:Int,h:Int){
        setMeasuredDimension(MeasureSpec.getSize(w),MeasureSpec.getSize(h))
    }
    private val pocket=RectF()
    override fun onDraw(c:Canvas){
        val p=qty.ink
        draw.style=Paint.Style.FILL
        draw.color=blend(blend(p.bg,p.shadow,.31f),0xffe6eef7.toInt(),p.light)
        c.drawRoundRect(pocket,pocket.height()/2,pocket.height()/2,draw)
        if(p.light>0f){
            draw.color=blend(draw.color,Color.WHITE,p.light)
            c.drawRoundRect(minus.right.toFloat(),pocket.top+dp*3,plus.left.toFloat(),pocket.bottom-dp*3,17f*dp,17f*dp,draw)
        }
        draw.color=blend(p.bg,p.fg,.133f*(1f-p.light))
        val y=pocket.centerY()
        if(p.light<.99f)for(x in listOf(minus.right,plus.left))c.drawRect(x-.5f*dp,y-8*dp,x+.5f*dp,y+8*dp,draw)
    }
    override fun onLayout(changed:Boolean,l:Int,t:Int,r:Int,b:Int){
        val w=(width-pad.left-pad.right)/dp
        val h=(height-pad.top-pad.bottom)/dp
        if(w<1||h<1)return
        val wide=w>=600f||w>h
        val compact=h<620f
        val header=if(wide)min(98f,max(26f,h*.107f)) else if(compact)27f else 38f
        val headerH=header+23f
        val groupWidth=if(wide)min(w-20f, min(854f,max(590f,h*1.86f))) else w
        val col=groupWidth/(if(wide)2 else 1)
        val lhs=if(wide)w/2-col*.5f else w*.5f
        val rhs=if(wide)w/2+col*.5f else w*.5f
        val tiny=wide&&h<354f
        val bodyW=col-(if(tiny)20f else 36f)
        val btnH=if(tiny)50f else max(64f,min(82f,sp(18f)/dp*1.6f+20f))
        val btnW=if(wide)min(col-36f,320f) else min(w-64f,432f)
        fun label(v:TextView,spValue:Float,limit:Float){
            val px=min(sp(spValue),d(limit).toFloat())
            if(abs(v.textSize-px)>.1f)v.setTextSize(TypedValue.COMPLEX_UNIT_PX,px)
        }
        label(title,20f,if(compact)21f else 26f)
        label(hint,14f,min(if(compact)18f else 23f,bodyW/7.8f))
        label(tally,12f,15f)
        val shakeOn=sensor.supported && shake.checked
        val prompt=if(shakeOn)"흔들거나 눌러서 굴리세요" else "버튼이나 주사위를 눌러 굴리세요"
        val breaks=hint.paint.measureText(prompt)>bodyW*dp
        val copy=if(!breaks)prompt else if(shakeOn)"흔들거나 눌러서\n굴리세요" else "버튼이나 주사위를\n눌러 굴리세요"
        if(hint.text.toString()!=copy)hint.text=copy
        val hintH=hint.lineHeight/dp*(if(breaks)2 else 1)+4f
        cap=min(sp(48f),d(if(tiny)35f else if(compact)48f else 64f).toFloat())
        available=d(bodyW-6f).toFloat()
        resizeResult()
        val numH=cap*1.25f/dp+1f
        val hintGap=if(compact)5f else 10f
        val tallyH=if(count>1)20f else 0f
        val stack=numH+hintGap+hintH
        val inner=max(0f,h-headerH-stack-tallyH-48f-btnH)
        val controlGap=if(wide)(inner/4).coerceIn(6f,44f) else if(compact)14f else 21f
        val stageTop=if(wide){if(count>9)51f else 0f}else headerH+(if(count>9)48f else 0f)
        val bottomPad=if(compact)12f else 24f
        val wideTop=headerH+max(2f,(inner-2*controlGap)/2)
        val btnY=if(wide)min(h-8f-btnH/2,wideTop+tallyH+stack+2*controlGap+48f+btnH/2) else h-bottomPad-btnH/2
        val qtyY=btnY-btnH/2-controlGap-24f
        val gap=if(compact)10f else 27f
        val maxBody=qtyY-24f-controlGap-stack-gap-tallyH-stageTop
        val stageLimit=if(wide) min(col-4f,h-stageTop-2f) else min(w-6f,max(94f,maxBody)*1.66f)
        val side=min(200f,if(wide)stageLimit*.604f else min(stageLimit*.595f,maxBody)).coerceAtLeast(54f)
        val stage=if(length==1) min(stageLimit,side*1.78f) else min(stageLimit,396f)
        span=(stage*2/side).coerceAtLeast(3.24f)
        val visible=if(length==1)side else if(length==2)stage*.37f else if(length in 5..6)stage*.57f else stage*.876f
        val avail=qtyY-24f-controlGap-stack-gap-tallyH-stageTop
        val fit=if(!wide&&visible>avail)max(.38f,avail/visible) else 1f
        val canvasSize=stage*fit
        val actual=visible*fit
        val cy=if(wide)(stageTop+h)*.5f else stageTop+actual*.5f+max(0f,avail-actual)*.61f
        val resultY=if(wide)qtyY-24f-controlGap-stack+numH/2 else cy+actual/2+gap+tallyH+numH/2
        fun place(item:View,cx:Float,mid:Float,ww:Float,hh:Float){
            val px=max(1,d(ww))
            val py=max(1,d(hh))
            val x=pad.left+d(cx)-px/2
            val y=pad.top+d(mid)-py/2
            item.measure(MeasureSpec.makeMeasureSpec(px,MeasureSpec.EXACTLY),MeasureSpec.makeMeasureSpec(py,MeasureSpec.EXACTLY))
            item.layout(x,y,x+px,y+py)
        }
        val tex=d(canvasSize).coerceIn(2,840)
        if(lastFixed!=tex){surface.holder.setFixedSize(tex,tex);lastFixed=tex}
        place(surface,lhs,cy,canvasSize,canvasSize)
        place(facets,lhs,cy,canvasSize,canvasSize)
        val inset=if(wide)max(26f,(col-btnW)/2+12f) else min(40f,col*.105f)
        val offset=col/2-min(inset,max(24f,(col-246f)/2))
        val titleWidth=min(112f,2f*offset-108f).coerceAtLeast(1f)
        val titleCenter=rhs-max(0f,78f+titleWidth/2-offset)
        place(title,titleCenter,header,titleWidth,44f)
        place(shake,rhs-offset,header,48f,48f)
        place(settings,rhs+offset-48f,header,48f,48f)
        place(toggle,rhs+offset,header,48f,48f)
        place(die,lhs,cy,if(length==1)side else canvasSize*.91f,max(48f,actual))
        place(tally,rhs,resultY-numH/2-10f,bodyW,20f)
        place(number,rhs,resultY,bodyW,numH)
        val infoY=resultY+numH/2+hintGap+hintH/2
        place(hint,rhs,infoY,bodyW,hintH)
        place(details,rhs,min(infoY,qtyY-48f),min(bodyW,308f),48f)
        place(meter,rhs,infoY,min(236f,bodyW-24f),5f)
        val panelWidth=min(col-16f,378f)
        val selectorW=min(if(sides<=HUNDRED)86f else 119f,panelWidth*.36f)
        val qWidth=min(if(count<1000)78f else 132f,panelWidth-selectorW-106f).coerceAtLeast(48f)
        val cx=rhs+(selectorW+10f)/2
        place(selector,rhs-(qWidth+106f)/2,qtyY,selectorW,48f)
        place(minus,cx-qWidth/2-24f,qtyY,48f,48f)
        place(qty,cx,qtyY,qWidth,48f)
        place(plus,cx+qWidth/2+24f,qtyY,48f,48f)
        pocket.set(minus.left.toFloat(),minus.top.toFloat(),plus.right.toFloat(),plus.bottom.toFloat())
        val pageW=min(col-108f,if(count<=9999)124f else 188f).coerceAtLeast(60f)
        place(back,lhs-pageW/2-24f,stageTop-24f,48f,48f)
        place(range,lhs,stageTop-24f,pageW,48f)
        place(next,lhs+pageW/2+24f,stageTop-24f,48f,48f)
        button.pad=d(26f)
        button.labelSize=min(sp(18f),d(if(tiny)21f else 30f).toFloat())
        place(button,rhs,btnY,btnW+52f,btnH+52f)
        refresh()
    }
}
