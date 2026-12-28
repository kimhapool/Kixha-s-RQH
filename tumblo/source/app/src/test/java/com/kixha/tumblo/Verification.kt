package com.kixha.tumblo

import org.junit.Assert.*
import org.junit.Test
import java.math.BigInteger
import java.util.concurrent.atomic.AtomicBoolean
import kotlin.math.*

class Verification {
    @Test fun meshes(){
        for(n in 2..100){
            val solid=Solid(BigInteger.valueOf(n.toLong()))
            assertEquals(n,solid.n)
            if(n>=4)assertEquals(n,solid.facets.size)
            for(i in 0 until n){
                assertTrue("radius $n $i",solid.facets[i].radius>.001f)
                assertEquals(i,solid.highest(solid.aligned(i)))
            }
        }
    }
    @Test fun collisionAndLanding(){
        for(n in listOf(2L,3,4,5,6,7,8,10,12,20,37,100,101,Long.MAX_VALUE)){
            val solid=Solid(BigInteger.valueOf(n))
            val tray=Tray(solid,solid.rest(List(9){BigInteger.ZERO}),74L)
            for(i in 0..122){
                val samples=tray.sample(i*10f)
                for(s in samples){
                    assertTrue("floor $i",s.y>=solid.height(s.pose)-.0001f)
                    assertEquals(1f,s.pose.rotate(X).size,.0001f)
                    assertTrue(s.x.isFinite() && s.z.isFinite())
                }
            }
            val final=tray.sample(DURATION)
            assertTrue("wall $n",tray.wallHits>0)
            assertTrue("floor $n",tray.floorHits>0)
            assertTrue("pair $n",tray.pairHits>0)
            for((i,s) in final.withIndex()){
                assertTrue(s.value.signum()>0 && s.value<=solid.sides)
                if(!solid.barrel)assertEquals(s.value.toInt(),(solid.highest(s.pose)+s.offset)%solid.n+1)
                assertEquals(home(i,9).x,s.x,.0001f)
            }
        }
    }
    @Test fun independentOfRefreshRate(){
        val model=Solid(SIX)
        val start=model.rest(List(9){BigInteger.ZERO})
        val world=Tray(model,start,44L)
        for(i in 0..72)world.sample(i*16.66f)
        assertEquals(Tray(model,start,44L).sample(DURATION),world.sample(DURATION))
    }
    @Test fun hugeSidesAndVisiblePage(){
        for(n in listOf(SIX,HUNDRED,HUNDRED+BigInteger.ONE,BigInteger.valueOf(Long.MAX_VALUE),BigInteger.TEN.pow(120)+SIX)){
            val values=listOf(BigInteger.ONE,n,SIX,BigInteger.ONE)
            val b=Batch(22,42L,n,2,values)
            assertEquals(values,b.faces(2))
            val all=(0L..b.last).flatMap(b::faces)
            assertTrue(all.all{it.signum()>0 && it<=n})
            val stats=b.aggregate(AtomicBoolean(false)){}!!
            assertEquals(all.fold(BigInteger.ZERO,BigInteger::add),stats.total)
            assertEquals(all.count{it==n}.toLong(),stats.maximums)
            assertEquals(22L,stats.count)
            assertEquals(if(n<=HUNDRED)n.toInt() else 10,stats.hits.size)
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
                assertTrue(values.all{it.toInt() in 1..6})
                seen+=values.size.toLong()
                sum+=values.sumOf{it.toLong()}
                values.forEach{counts[it.toInt()-1]++}
            }
            assertEquals(n,seen)
            val totals=b.aggregate(AtomicBoolean(false)){}!!
            assertEquals(fmt(sum),totals.formatted)
            assertArrayEquals(counts,totals.hits)
            assertEquals(n,totals.count)
        }
    }
    @Test fun virtualSectors(){
        val size=BigInteger.valueOf(101)
        val barrel=Solid(size)
        val p=barrel.support(Q(),Y)
        assertEquals(.96f,p.y,.00001f)
        assertEquals(.96f*tan(PI.toFloat()/101),p.z,.00001f)
        val huge=Solid(BigInteger.TEN.pow(1000))
        assertTrue(huge.facets.size<50)
        assertEquals(.96f,huge.support(Q(),Z).z,.00001f)
    }
    @Test fun binsAndEndpoints(){
        for(n in listOf(101,223,1000000,Int.MAX_VALUE)){
            val b=Batch(13_741,1L,BigInteger.valueOf(n.toLong()))
            val histogram=LongArray(10)
            var total=0L
            for(i in 0..b.last)for(v in b.faces(i)){
                total+=v.toLong()
                histogram[((v.toLong()-1)*10/n).toInt()]++
            }
            val stats=b.aggregate(AtomicBoolean(false)){}!!
            assertEquals(BigInteger.valueOf(total),stats.total)
            assertArrayEquals(histogram,stats.hits)
        }
    }
    @Test fun maxAndCancel(){
        val b=Batch(Long.MAX_VALUE,275L)
        assertEquals(Long.MAX_VALUE,b.last*9+b.faces(b.last).size)
        assertEquals(b.faces(b.last),b.faces(b.last))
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
