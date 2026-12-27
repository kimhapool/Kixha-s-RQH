package com.kixha.tumblo

import android.content.Context
import java.nio.ByteBuffer
import java.security.SecureRandom
import kotlin.math.*

internal fun ease(t: Float): Float {
    val x = t.coerceIn(0f, 1f)
    return x*x*(3f-2f*x)
}
internal fun step(t: Float, a: Float, b: Float) = ease((t-a)/(b-a))

/** Row-major rotation. +Y is up. A die keeps the same opposite faces throughout a roll. */
internal class Pose(val r: FloatArray) {
    operator fun times(b: Pose) = Pose(FloatArray(9) { i ->
        val j=i/3*3
        val k=i%3
        r[j]*b.r[k]+r[j+1]*b.r[3+k]+r[j+2]*b.r[6+k]
    })
    fun yaw(rad: Float): Pose {
        val c=cos(rad)
        val s=sin(rad)
        return Pose(floatArrayOf(c,0f,s, 0f,1f,0f, -s,0f,c))*this
    }
    fun face(): Int = when {
        abs(r[3])>.99f -> if(r[3]>0) 3 else 4
        abs(r[4])>.99f -> if(r[4]>0) 1 else 6
        else -> if(r[5]>0) 2 else 5
    }
    fun align(): Float {
        val horizontal=if(face()==3 || face()==4) 2 else 0
        val angle=atan2(r[6+horizontal],r[horizontal])
        val period=if(face() in listOf(1,4,5)) (PI/2).toFloat() else PI.toFloat()
        return angle-period*round(angle/period)
    }
    fun exact()=Pose(FloatArray(9){ round(r[it]) })
    fun columns()=FloatArray(9){r[(it%3)*3+it/3]}
    companion object {
        val initial=Pose(floatArrayOf(1f,0f,0f,0f,1f,0f,0f,0f,1f))
    }
}

internal data class Shot(val pose: Pose, val x: Float=0f, val z: Float=0f, val y: Float=1f, val zoom: Float=0f)
internal class MotionBank(context: Context) {
    // 6 local landing faces x 12 rigid-body simulations x 97 position/quaternion keys.
    val data=FloatArray(6*12*97*7)
    private val random=SecureRandom()
    init {
        val bytes=context.assets.open("toss.bin").use { it.readBytes() }
        check(bytes.size==data.size*4)
        ByteBuffer.wrap(bytes).asFloatBuffer().get(data)
    }
    fun seed()=random.nextLong()
    fun roll(start: Pose,face:Int):Throw {
        // A cube rotation maps the six local landing faces one-to-one.
        val variant=random.nextInt(12)
        for(k in 0..5){
            val motion=Throw(data,k*12+variant,start)
            if(motion.end.face()==face)return motion
        }
        error("Unreachable die face")
    }
}

internal class Throw(private val data: FloatArray, index: Int, private val start: Pose) {
    private val base=index*97*7
    private fun at(frame:Int, k:Int)=data[base+frame*7+k]
    private fun pose(frame:Int, t:Float): Pose {
        fun q(n:Int)=at(frame,n)+(at(frame+1,n)-at(frame,n))*t
        val x=q(3)
        val y=q(4)
        val z=q(5)
        val w=q(6)
        val a=2f/(x*x+y*y+z*z+w*w)
        return Pose(floatArrayOf(
            1-a*(y*y+z*z),a*(x*y-z*w),a*(x*z+y*w),
            a*(x*y+z*w),1-a*(x*x+z*z),a*(y*z-x*w),
            a*(x*z-y*w),a*(y*z+x*w),1-a*(x*x+y*y)
        ))*start
    }
    private val landing=pose(95,1f)
    private val correction=landing.align()
    val end=landing.yaw(correction).exact()
    fun sample(part:Float): Shot {
        if(part>=1) return Shot(end)
        val u=96f*part.coerceIn(0f,1f)
        val i=u.toInt().coerceAtMost(95)
        val f=u-i
        fun p(k:Int)=at(i,k)+(at(i+1,k)-at(i,k))*f
        val phase=step(part,.08f,.98f)
        val zoom=step(part,0f,.18f)*(1-step(part,.55f,1f))
        val m=pose(i,f).yaw(correction*step(part,.12f,.99f))
        val y=max(p(1),.36f+.64f*(abs(m.r[3])+abs(m.r[4])+abs(m.r[5])))
        return Shot(m, .36f*tanh(.95f*(p(0)-at(96,0)*phase)),
            .32f*tanh(.95f*(p(2)-at(96,2)*phase)),y,zoom)
    }
}
