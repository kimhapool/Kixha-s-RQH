package com.kixha.tumblo

import java.math.BigInteger
import org.junit.Assert.*
import org.junit.Test

class Sampling {
    @Test fun checkNumbering(){
        for(n in listOf(2,3,4,5,6,7,8,10,12,20)){
            val s=Solid(BigInteger.valueOf(n.toLong()))
            val hist=IntArray(n)
            val start=s.rest(List(1){BigInteger.ZERO})
            repeat(3000){
                val landing=Tray(s,start,it.toLong()).sample(DURATION)[0]
                hist[landing.value.toInt()-1]++
            }
            println("D$n "+hist.joinToString())
            val expected=3000.0/n
            assertTrue("gross skew D$n",hist.all{ kotlin.math.abs(it-expected)<5.5*kotlin.math.sqrt(expected) })
        }
    }
}
