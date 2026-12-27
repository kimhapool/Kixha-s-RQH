package com.kixha.tumblo

import org.junit.Assert.*
import org.junit.Test
import java.io.File
import java.nio.ByteBuffer
import java.util.concurrent.atomic.AtomicBoolean
import kotlin.math.*

class Verification {
    @Test fun orientations(){
        val data=FloatArray(72*97*7)
        ByteBuffer.wrap(File("src/main/assets/toss.bin").readBytes()).asFloatBuffer().get(data)
        val axes=listOf(1f,0f,-1f)
        val poses=mutableListOf<Pose>()
        for(a in axes)for(b in axes)for(c in axes){
            if(abs(a)+abs(b)+abs(c)!=1f)continue
            for(x in axes)for(y in axes)for(z in axes){
                if(abs(x)+abs(y)+abs(z)!=1f||a*x+b*y+c*z!=0f)continue
                poses.add(Pose(floatArrayOf(a,b,c,x,y,z,b*z-c*y,c*x-a*z,a*y-b*x)))
            }
        }
        assertEquals(24,poses.size)
        for(pose in poses){
            val counts=IntArray(7)
            for(variant in 0..11){
                val outcomes=mutableSetOf<Int>()
                for(face in 0..5){
                    val roll=Throw(data,face*12+variant,pose)
                    assertArrayEquals(pose.r,roll.sample(0f).pose.r,.001f)
                    val end=roll.end
                    assertArrayEquals(end.r,roll.sample(.999999f).pose.r,.003f)
                    outcomes.add(end.face())
                    counts[end.face()]++
                    if(end.face()==6)assertEquals(1f,abs(end.r[0]),.001f)
                    for(k in 0..96){
                        val s=roll.sample(k/96f)
                        val a=s.pose.r
                        val h=.36f+.64f*(abs(a[3])+abs(a[4])+abs(a[5]))
                        assertTrue(s.y+.0001f>=h)
                        for(row in 0..2){
                            val v=row*3
                            assertEquals(1f,a[v]*a[v]+a[v+1]*a[v+1]+a[v+2]*a[v+2],.001f)
                        }
                    }
                }
                assertEquals(6,outcomes.size)
            }
            assertArrayEquals(intArrayOf(0,12,12,12,12,12,12),counts)
        }
    }
    @Test fun sumAndPaging(){
        for(n in listOf(1L,2,9,10,43,2048,2049,1000000)){
            val b=Batch(n,12345678L)
            val counts=LongArray(6)
            var seen=0L
            var sum=0L
            for(page in b.last downTo 0L){
                val values=b.faces(page)
                assertTrue(values.all{it in 1..6})
                seen+=values.size
                sum+=values.sum()
                values.forEach{counts[it-1]++}
            }
            assertEquals(n,seen)
            val totals=b.aggregate(AtomicBoolean(false)){}!!
            assertEquals(fmt(sum),totals.formatted)
            assertArrayEquals(counts,totals.hits)
            assertEquals(n,totals.count)
        }
    }
    @Test fun maxAndCancel(){
        val b=Batch(Long.MAX_VALUE,275L)
        assertEquals(Long.MAX_VALUE,b.last*9+b.faces(b.last).size)
        assertArrayEquals(b.faces(b.last),b.faces(b.last))
        assertNull(b.aggregate(AtomicBoolean(true)){})
    }
    @Test fun sumBeyondLong(){
        val stats=Breakdown(longArrayOf(0L,0L,0L,0L,0L,Long.MAX_VALUE))
        assertEquals("55,340,232,221,128,654,842",stats.formatted)
    }
    @Test fun cancellationAndResume(){
        val b=Batch(120_000_000L,42L)
        val cancel=AtomicBoolean(false)
        var done=0L
        val stopped=b.aggregate(cancel){done=it;cancel.set(true)}
        assertNull(stopped)
        assertTrue(done in 1L until b.count)
        cancel.set(false)
        val actual=b.aggregate(cancel){}!!
        assertEquals(b.count,actual.count)
        assertArrayEquals(Batch(b.count,b.seed).aggregate(cancel){}!!.hits,actual.hits)
    }
}
