package com.kixha.tumblo

import java.math.BigInteger
import java.util.SplittableRandom
import kotlin.math.*

internal fun ease(t:Float):Float{
    val x=t.coerceIn(0f,1f)
    return x*x*(3f-2f*x)
}
internal fun step(t:Float,a:Float,b:Float)=ease((t-a)/(b-a))
internal const val DURATION=1240f
internal data class Shot(val pose:Q,val x:Float,val z:Float,val y:Float,val zoom:Float,val value:BigInteger,val offset:Int=0)

internal fun home(i:Int,n:Int):V{
    val cols=when(n){1->1;in 2..4->2;else->3}
    val rows=(n+cols-1)/cols
    val row=i/cols
    val width=min(cols,n-row*cols)
    return V((i%cols-(width-1)*.5f)*2.94f,0f,(row-(rows-1)*.5f)*2.94f)
}

internal fun Solid.rest(values:List<BigInteger>):List<Shot> = values.mapIndexed{i,v->
    val p=home(i,values.size)
    val q=aligned(if(v.signum()==0||barrel)0 else v.toInt()-1)
    Shot(q,p.x,p.z,height(q),0f,v)
}

/** A shared tray. Use a fixed integration interval even on variable refresh displays. */
internal class Tray(val solid:Solid,initial:List<Shot>,val seed:Long,entropy:java.util.Random?=null){
    private val r=SplittableRandom(seed xor 483017L)
    private fun uniform(a:Float,b:Float)=a+(b-a)*r.nextDouble().toFloat()
    private val count=initial.size
    private val numbering=SplittableRandom(entropy?.nextLong()?:r.split().nextLong())
    // A uniformly random zero sector avoids modulo bias even if the drum stops
    // at an angle that is more common than others. No list of N panels is needed.
    private val zeroSectors=if(!solid.barrel)emptyList() else List(count){
        if(entropy==null)Batch.draw(r,solid.sides)-BigInteger.ONE else {
            var offset:BigInteger
            do {offset=BigInteger(solid.sides.bitLength(),entropy)}while(offset>=solid.sides)
            offset
        }
    }
    private fun sector(id:Int,q:Q):BigInteger{
        val up=Q(q.w,-q.x,-q.y,-q.z).rotate(Y)
        val angle=atan2(up.z.toDouble(),up.y.toDouble())
        val phase=(angle/(2*PI)+1.0)%1.0
        val tick=BigInteger.valueOf((phase*(1L shl 52)).toLong())
        val step=solid.sides.multiply(tick).shiftRight(52)
        return (step+zeroSectors[id]).mod(solid.sides)+BigInteger.ONE
    }
    private val cols=if(count==1)1 else if(count<=4)2 else 3
    private val half=if(count==1)2.06f else cols*1.47f+.36f
    private val gravity=V(0f,-51f,0f)
    private val down=Y*(-1f)
    private val walls=arrayOf(X,X*(-1f),Z,Z*(-1f))
    private val dt=1f/120f
    private var ticks=0
    var floorHits=0
        private set
    var wallHits=0
        private set
    var pairHits=0
        private set
    private inner class Body(val id:Int,shot:Shot){
        var anchor=home(id,count)
        var p=V(shot.x,shot.y,shot.z)
        var q=shot.pose
        private val direction=if(count==1)uniform(0f,6.283f) else
            atan2(-anchor.z,-anchor.x)+uniform(-.92f,.92f)
        var v=V(cos(direction)*uniform(4.6f,8.8f),uniform(10.4f,13.3f),sin(direction)*uniform(4.6f,8.8f))
        var spin=V(uniform(-1f,1f),uniform(-.72f,.72f),uniform(-1f,1f)).unit()*uniform(14f,25f)
        // Keep numbering fixed throughout flight. A uniform shift, independent
        // of the impulses, makes differently sized faces equally likely labels.
        val offset=if(solid.cube || solid.barrel)0 else numbering.nextInt(solid.n)
        var value=shot.value
        var target=shot.pose
        fun kick(arm:V,impulse:V){
            v+=impulse
            spin+=(arm cross impulse)*1.55f
        }
        fun contact(normal:V,limit:Float,wall:Boolean){
            val arm=solid.support(q,normal*(-1f))
            val depth=limit-((p+arm) dot normal)
            if(depth<=0f)return
            p+=normal*depth
            val speed=v+(spin cross arm)
            val normalSpeed=speed dot normal
            if(normalSpeed>=0f)return
            if(normalSpeed< -1.8f){if(wall)wallHits++ else floorHits++}
            val lever=arm cross normal
            val bounce=if(normalSpeed< -2.4f)if(wall).59f else .36f else 0f
            val force=-(1f+bounce)*normalSpeed/(1f+1.55f*(lever dot lever))
            val slip=speed-normal*normalSpeed
            kick(arm,normal*force-slip*min(.32f,.36f*force/max(.0001f,slip.size)))
            if(!wall)spin*=.937f
        }
        fun bounds(){
            for(wall in walls) contact(wall,-half,true)
            contact(Y,0f,false)
        }
        fun advance(){
            v+=gravity*dt
            v*=.996f
            spin*=.9945f
            val w=spin.size
            if(w>.00001f)q=(Q.turn(spin*(1f/w),w*dt)*q).unit()
            p+=v*dt
            bounds()
        }
    }
    private var bodies=initial.mapIndexed{i,s->Body(i,s)}

    // Contact impulse and tangential friction between two finite-mass bodies.
    private fun collide(a:Body,b:Body){
        val diff=b.p-a.p
        val d2=diff dot diff
        if(d2>9.8f)return
        val distance=sqrt(d2)
        val axis=if(distance<.0001f)X else diff*(1f/distance)
        val aa=solid.support(a.q,axis)
        val bb=solid.support(b.q,axis*(-1f))
        val overlap=((aa-bb) dot axis)-distance
        if(overlap<=0f)return
        val fix=axis*(overlap*.49f)
        a.p-=fix;b.p+=fix
        val ra=(diff+aa+bb)*.5f
        val rb=ra-diff
        val rel=b.v+(b.spin cross rb)-a.v-(a.spin cross ra)
        val approach=rel dot axis
        if(approach>=0f)return
        if(approach< -1f)pairHits++
        val l=ra cross axis
        val m=rb cross axis
        val force=-(if(approach< -1f)1.58f else 1f)*approach/(2f+1.55f*((l dot l)+(m dot m)))
        val slip=rel-axis*approach
        val hit=axis*force-slip*min(.15f,.24f*force/max(slip.size,.0001f))
        a.kick(ra,hit*(-1f));b.kick(rb,hit)
    }
    private fun integrate(){
        for(b in bodies)b.advance()
        if(count>1)repeat(3){
            for(i in 0 until count)for(j in 0 until i)collide(bodies[j],bodies[i])
            for(b in bodies)b.bounds()
        }
        ticks++
        if(ticks==114){
            // Assign row-major reading positions by proximity after impacts.
            bodies=bodies.sortedBy{it.p.z}.chunked(cols).flatMap{row->row.sortedBy{it.p.x}}
            for((i,b) in bodies.withIndex()){
                b.anchor=home(i,count)
                val face=solid.highest(b.q)
                b.value=if(solid.barrel)sector(b.id,b.q) else BigInteger.valueOf((face+b.offset)%solid.n+1L)
                b.target=solid.aligned(if(solid.barrel)0 else face)
            }
        }
    }
    fun sample(ms:Float):List<Shot>{
        val limit=(ms*.12f).toInt().coerceIn(0,114)
        while(ticks<limit)integrate()
        val align=step(ms,950f,DURATION)
        val zoom=step(ms,0f,145f)*(1f-align)
        return bodies.map{b->
            val q=if(align<=0f)b.q else b.q.mix(b.target,align)
            val p=b.p*(1f-align)+b.anchor*align
            val floor=solid.height(q)
            Shot(q,p.x,p.z,max(floor,p.y+floor*align),zoom,b.value,b.offset)
        }
    }
}
