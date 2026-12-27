package com.kixha.tumblo

import java.math.BigInteger
import java.util.SplittableRandom
import java.util.concurrent.atomic.AtomicBoolean
import kotlin.math.min

internal const val ASYNC_THRESHOLD = 2048L

internal class Breakdown(val hits:LongArray) {
    init { require(hits.size==6 && hits.all { it>=0 }) }
    val count = hits.sum()
    val total = hits.foldIndexed(BigInteger.ZERO) { i, sum, n ->
        sum + BigInteger.valueOf(n) * BigInteger.valueOf(i+1L)
    }
    val formatted = "%,d".format(java.util.Locale.US,total)
}

// Each page replays its own stream. Aggregation and the visible grid share that stream.
internal class Batch(val count:Long,val seed:Long) {
    init { require(count>0) }
    val last=(count-1)/9
    fun length(page:Long):Int {
        require(page in 0..last)
        return min(9L,count-page*9).toInt()
    }
    private fun random(page:Long)=SplittableRandom(seed+page*6364136223846793005L)
    fun faces(page:Long):IntArray {
        val r=random(page)
        return IntArray(length(page)){r.nextInt(6)+1}
    }
    // Resume the same batch after a short interruption. A second worker waits
    // for the old one to observe cancellation before touching the counters.
    private var page=0L
    private val bins=LongArray(6)
    @Synchronized fun aggregate(cancel:AtomicBoolean, progress:(Long)->Unit):Breakdown? {
        var stamp=System.nanoTime()
        while(page<=last) {
            if(cancel.get() || Thread.currentThread().isInterrupted) return null
            val end=min(last+1,page+1024L)
            while(page<end) {
                val r=random(page)
                repeat(length(page)){ bins[r.nextInt(6)]++ }
                page++
            }
            if(page<=last && System.nanoTime()-stamp>=100_000_000L){
                progress(page*9)
                stamp=System.nanoTime()
            }
        }
        return if(cancel.get()) null else Breakdown(bins.copyOf())
    }
}
