package com.kixha.tumblo

import java.math.BigInteger
import java.util.SplittableRandom
import java.util.concurrent.atomic.AtomicBoolean
import kotlin.math.min

internal const val ASYNC_THRESHOLD=2048L
internal val SIX=BigInteger.valueOf(6)
internal val HUNDRED=BigInteger.valueOf(100)
internal fun BigInteger.short(digits:Int=12):String {
    val s=toString()
    return if(s.length<=digits)s else s.take(digits/2)+"…"+s.takeLast(digits/2)
}
internal fun BigInteger.printed()="%,d".format(java.util.Locale.US,this)

internal class Breakdown(val hits:LongArray, val sides:BigInteger=SIX,
                         val total:BigInteger=hits.foldIndexed(BigInteger.ZERO){i,a,n->
                             a+BigInteger.valueOf(n)*BigInteger.valueOf(i+1L)
                         }, val maximums:Long=hits.last()) {
    val count=hits.sum()
    val formatted=total.printed()
    val grouped=sides>HUNDRED
    fun range(i:Int):String {
        if(!grouped)return (i+1).toString()
        fun edge(k:Int)=(sides*BigInteger.valueOf(k.toLong())+BigInteger.valueOf(9))/BigInteger.TEN
        return (edge(i)+BigInteger.ONE).printed()+" – "+edge(i+1).printed()
    }
}

// Only the active page has simulated bodies. Save their actual landing values once.
// Each remaining page has an independent replayable stream.
internal class Batch(val count:Long,val seed:Long,val sides:BigInteger=SIX,
                     val physicalPage:Long=-1L,val physical:List<BigInteger> = emptyList()){
    val last=(count-1)/9
    private val small=if(sides<=HUNDRED)sides.toInt() else 0
    init{
        require(count>0 && sides>=BigInteger.valueOf(2))
        if(physicalPage>=0)require(physical.size==length(physicalPage) && physical.all{it.signum()>0 && it<=sides})
    }
    fun length(page:Long):Int {
        require(page in 0..last)
        return min(9L,count-page*9).toInt()
    }
    private fun random(page:Long)=SplittableRandom(seed+page*6364136223846793005L)
    fun faces(page:Long):List<BigInteger>{
        if(physicalPage>=0 && page==physicalPage)return physical
        val r=random(page)
        return List(length(page)){draw(r,sides)}
    }
    private var page=0L
    private val medium=if(sides.bitLength()<=31)sides.toLong() else 0L
    private val bins=LongArray(if(small>0)small else 10)
    private var total=BigInteger.ZERO
    private var maxCount=0L
    @Synchronized fun aggregate(cancel:AtomicBoolean, progress:(Long)->Unit):Breakdown? {
        var stamp=System.nanoTime()
        while(page<=last){
            if(cancel.get()||Thread.currentThread().isInterrupted)return null
            val end=min(last+1,page+if(small>0)1024L else 16L)
            var subtotal=0L
            while(page<end){
                if(small>0){
                    if(page==physicalPage)for(v in physical)bins[v.toInt()-1]++
                    else {
                        val r=random(page)
                        repeat(length(page)){bins[r.nextInt(small)]++}
                    }
                } else if(medium>0L && page!=physicalPage){
                    val r=random(page)
                    repeat(length(page)){
                        val v=r.nextLong(medium)
                        subtotal+=v+1
                        if(v==medium-1)maxCount++
                        bins[(v*10/medium).toInt()]++
                    }
                } else {
                    for(v in faces(page)){
                        total+=v
                        if(v==sides)maxCount++
                        bins[(((v-BigInteger.ONE)*BigInteger.TEN)/sides).toInt()]++
                    }
                }
                page++
            }
            if(subtotal!=0L)total+=BigInteger.valueOf(subtotal)
            if(page<=last && System.nanoTime()-stamp>=100_000_000L){
                progress(page*9)
                stamp=System.nanoTime()
            }
        }
        if(cancel.get())return null
        return if(small>0)Breakdown(bins.copyOf(),sides)
               else Breakdown(bins.copyOf(),sides,total,maxCount)
    }
    companion object {
        // Rejection sampling also covers bounds beyond the range of Long.
        fun draw(r:SplittableRandom,n:BigInteger):BigInteger{
            if(n<=HUNDRED)return BigInteger.valueOf(r.nextInt(n.toInt()).toLong()+1)
            if(n.bitLength()<64)return BigInteger.valueOf(r.nextLong(n.toLong())+1)
            val bits=(n-BigInteger.ONE).bitLength()
            val bytes=ByteArray((bits+7)/8)
            while(true){
                var word=0L
                for(i in bytes.indices){
                    if(i%8==0)word=r.nextLong()
                    bytes[i]=word.toByte()
                    word=word ushr 8
                }
                bytes[0]=(bytes[0].toInt() and (255 ushr (bytes.size*8-bits))).toByte()
                val candidate=BigInteger(1,bytes)
                if(candidate<n)return candidate+BigInteger.ONE
            }
        }
    }
}
