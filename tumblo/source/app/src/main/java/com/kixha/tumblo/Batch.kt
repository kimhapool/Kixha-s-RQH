package com.kixha.tumblo

import java.math.BigInteger
import java.util.SplittableRandom
import java.util.concurrent.atomic.AtomicBoolean
import kotlin.math.min

// Each page replays its own stream. Totals and the visible grid use the same indices.
internal class Batch(val count:Long,val seed:Long) {
    val last=(count-1)/9
    fun length(page:Long)=min(9L,count-page*9).toInt()
    private fun random(page:Long)=SplittableRandom(seed+page*6364136223846793005L)
    fun faces(page:Long):IntArray {
        val r=random(page)
        return IntArray(length(page)){r.nextInt(6)+1}
    }
    fun sum(cancel:AtomicBoolean, progress:(String)->Unit):String? {
        var page=0L
        var total=BigInteger.ZERO
        var stamp=System.nanoTime()
        while(page<=last){
            if(cancel.get()||Thread.currentThread().isInterrupted)return null
            val end=min(last+1,page+8192L)
            var subtotal=0L
            while(page<end){
                val r=random(page)
                repeat(length(page)){subtotal+=r.nextInt(6)+1L}
                page++
            }
            total+=BigInteger.valueOf(subtotal)
            if(System.nanoTime()-stamp>250000000L){
                progress("계산 중 "+(100.0*page/(last+1)).toInt().coerceAtMost(99)+"%")
                stamp=System.nanoTime()
            }
        }
        return "%,d".format(java.util.Locale.US,total)
    }
}
