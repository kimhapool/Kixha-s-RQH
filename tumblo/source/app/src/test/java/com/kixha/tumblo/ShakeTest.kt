package com.kixha.tumblo

import org.junit.Assert.*
import org.junit.Test

class ShakeTest {
    @Test fun repeatedMotionNeedsRest(){
        val s=ShakeDetector()
        var rolls=0
        for(i in 0..160){
            val x=when{
                i<5 || i in 80..144 -> 0f
                i%12<6 -> 17f
                else -> -17f
            }
            if(s.sample(i*20L,x,9.81f,0f))rolls++
            if(i==140)assertEquals(1,rolls)
        }
        assertEquals(2,rolls)
    }
    @Test fun walkingTiltAndBump(){
        val s=ShakeDetector()
        for(i in 0..100){
            val angle=i*.03
            val g=9.8+2*kotlin.math.sin(i*.4)
            assertFalse(s.sample(i*20L,if(i==66)20f else 0f,
                (g*kotlin.math.sin(angle)).toFloat(),(g*kotlin.math.cos(angle)).toFloat()))
        }
    }
    @Test fun pauseDiscardsPartialGesture(){
        val s=ShakeDetector()
        assertFalse(s.sample(0,0f,9.8f,0f))
        assertFalse(s.sample(100,0f,9.8f,18f))
        s.reset()
        assertFalse(s.sample(120,0f,9.8f,0f))
        assertFalse(s.sample(230,0f,9.8f,-18f))
        assertTrue(s.sample(330,0f,9.8f,18f))
    }
}
