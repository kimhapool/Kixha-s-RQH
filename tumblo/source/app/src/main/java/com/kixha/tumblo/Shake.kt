package com.kixha.tumblo

import android.content.Context
import android.graphics.Canvas
import android.graphics.Paint
import android.hardware.Sensor
import android.hardware.SensorEvent
import android.hardware.SensorEventListener
import android.hardware.SensorManager
import android.view.accessibility.AccessibilityNodeInfo

// Sensor time is monotonic. Reject isolated impacts and wait for rest after a shake.
internal class ShakeDetector {
    private var last=-1L
    private var first=-1L
    private var blockedUntil=0L
    private var gx=0f
    private var gy=0f
    private var gz=0f
    private var ax=0f
    private var ay=0f
    private var az=0f

    fun reset() { last=-1L; first=-1L }
    fun sample(ms:Long, x:Float, y:Float, z:Float):Boolean {
        if(last<0 || ms-last>500 || ms<last){
            gx=x; gy=y; gz=z
            first=-1L
            last=ms
            return false
        }
        val dt=ms-last
        last=ms
        val dx=x-gx
        val dy=y-gy
        val dz=z-gz
        val rate=dt/(220f+dt)
        gx+=rate*dx; gy+=rate*dy; gz+=rate*dz
        val power=dx*dx+dy*dy+dz*dz
        if(ms<blockedUntil) {
            if(power>36f)blockedUntil=maxOf(blockedUntil,ms+420)
            return false
        }
        if(power<132.25f)return false
        if(first<0 || ms-first>460) {
            ax=dx; ay=dy; az=dz
            first=ms
        } else if(ms-first>=65) {
            val dot=dx*ax+dy*ay+dz*az
            if(dot<0 && dot*dot>.16f*power*(ax*ax+ay*ay+az*az)){
                first=-1L
                blockedUntil=ms+1100
                return true
            }
        }
        return false
    }
}

internal class ShakeInput(context:Context, private val trigger:()->Unit):SensorEventListener {
    private val manager=context.getSystemService(SensorManager::class.java)
    private val sensor=manager?.getDefaultSensor(Sensor.TYPE_ACCELEROMETER)
    val supported get()=sensor!=null
    private val detector=ShakeDetector()
    private var listening=false

    fun listen(enabled:Boolean) {
        if(listening==enabled || sensor==null)return
        detector.reset()
        if(enabled)listening=manager.registerListener(this,sensor,SensorManager.SENSOR_DELAY_GAME)
        else {
            listening=false
            manager.unregisterListener(this)
        }
    }
    override fun onAccuracyChanged(sensor:Sensor?,accuracy:Int)=Unit
    override fun onSensorChanged(e:SensorEvent) {
        val a=e.values
        if(listening && detector.sample(e.timestamp/1_000_000L,a[0],a[1],a[2]))trigger()
    }
}

internal class ShakeSwitch(context:Context):Control(context) {
    var checked=true
        set(value){field=value; invalidate()}
    init { contentDescription="흔들어서 굴리기" }
    override fun getAccessibilityClassName():CharSequence="android.widget.Switch"
    override fun onInitializeAccessibilityNodeInfo(info:AccessibilityNodeInfo) {
        super.onInitializeAccessibilityNodeInfo(info)
        info.isCheckable=true
        if(android.os.Build.VERSION.SDK_INT>=36){
            info.setChecked(if(checked)AccessibilityNodeInfo.CHECKED_STATE_TRUE else AccessibilityNodeInfo.CHECKED_STATE_FALSE)
        } else {
            @Suppress("DEPRECATION")
            info.isChecked=checked
        }
    }
    override fun onDraw(c:Canvas) {
        c.save()
        c.translate(width*.5f,height*.5f)
        val u=dp*if(isPressed).9f else 1f
        c.scale(u,u)
        brush.style=Paint.Style.FILL
        brush.color=if(checked)blend(ink.bg,ink.accent,.105f-.020f*ink.light)
                    else blend(ink.bg,ink.secondary,.09f)
        c.drawCircle(0f,0f,19f,brush)
        brush.style=Paint.Style.STROKE
        brush.strokeWidth=1.65f
        brush.strokeCap=Paint.Cap.ROUND
        brush.color=if(checked)ink.accent else ink.secondary
        c.rotate(if(checked)-14f else 0f)
        c.drawRoundRect(-5f,-8.5f,5f,8.5f,2f,2f,brush)
        c.drawLine(-1f,5.6f,1f,5.6f,brush)
        if(checked) {
            repeat(2) {
                c.drawArc(3f,-6f,8.4f,6f,-45f,90f,false,brush)
                c.drawArc(3f,-8.6f,11.6f,8.6f,-48f,96f,false,brush)
                c.rotate(180f)
            }
        } else c.drawLine(-9f,9f,9f,-9f,brush)
        c.restore()
        focusRect.set(dp,dp,width-dp,height-dp)
        focusRing(c,focusRect,width*.5f)
    }
}
