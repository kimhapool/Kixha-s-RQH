package com.kixha.tumblo

import java.math.BigInteger
import kotlin.math.*

internal data class V(val x:Float,val y:Float,val z:Float){
    operator fun plus(a:V)=V(x+a.x,y+a.y,z+a.z)
    operator fun minus(a:V)=V(x-a.x,y-a.y,z-a.z)
    operator fun times(t:Float)=V(x*t,y*t,z*t)
    infix fun dot(a:V)=x*a.x+y*a.y+z*a.z
    infix fun cross(a:V)=V(y*a.z-z*a.y,z*a.x-x*a.z,x*a.y-y*a.x)
    val size get()=sqrt(this dot this)
    fun unit()=this*(1f/max(size,1e-8f))
}
internal val X=V(1f,0f,0f)
internal val Y=V(0f,1f,0f)
internal val Z=V(0f,0f,1f)
internal val ZERO=V(0f,0f,0f)
internal data class Q(val w:Float=1f,val x:Float=0f,val y:Float=0f,val z:Float=0f){
    operator fun times(b:Q)=Q(w*b.w-x*b.x-y*b.y-z*b.z,w*b.x+x*b.w+y*b.z-z*b.y,
        w*b.y-x*b.z+y*b.w+z*b.x,w*b.z+x*b.y-y*b.x+z*b.w)
    fun unit():Q{
        val f=1f/sqrt(w*w+x*x+y*y+z*z)
        return Q(w*f,x*f,y*f,z*f)
    }
    fun rotate(p:V):V{
        val a=2f*(y*p.z-z*p.y)
        val b=2f*(z*p.x-x*p.z)
        val c=2f*(x*p.y-y*p.x)
        return V(p.x+w*a+y*c-z*b,p.y+w*b+z*a-x*c,p.z+w*c+x*b-y*a)
    }
    fun mix(b:Q,t:Float):Q{
        val u=1f-t
        val k=if(w*b.w+x*b.x+y*b.y+z*b.z<0)-t else t
        return Q(w*u+b.w*k,x*u+b.x*k,y*u+b.y*k,z*u+b.z*k).unit()
    }
    fun columns()=floatArrayOf(1-2*(y*y+z*z),2*(x*y+w*z),2*(x*z-w*y),
        2*(x*y-w*z),1-2*(x*x+z*z),2*(y*z+w*x),2*(x*z+w*y),2*(y*z-w*x),1-2*(x*x+y*y))
    companion object{
        fun turn(axis:V,angle:Float):Q{
            val s=sin(angle*.5f)
            return Q(cos(angle*.5f),axis.x*s,axis.y*s,axis.z*s)
        }
        fun up(n:V):Q{
            if(n.y<-.99999f)return Q(0f,1f)
            val a=n cross Y
            return Q(1f+n.y,a.x,a.y,a.z).unit()
        }
    }
}

internal data class Facet(val normal:V,val corners:List<V>,val center:V,val radius:Float)
internal class Solid(val sides:BigInteger){
    val barrel=sides>HUNDRED
    val n=if(barrel)36 else sides.toInt()
    val cube=n==6
    private val pitch=if(barrel)(2*PI/sides.toDouble()) else 0.0
    private val normals=ArrayList<V>()
    private val offsets=ArrayList<Float>()
    val facets:List<Facet>
    val points:List<V>
    val lettering:List<Pair<V,V>>
    private fun add(a:V,d:Float=1f){normals+=a.unit();offsets+=d}
    private fun ring(k:Int,axis:V,h:Float,phase:Float=0f){
        for(i in 0 until k){
            val a=2f*PI.toFloat()*(i+phase)/k
            add(if(axis==Y)V(cos(a),h,sin(a)) else V(h,cos(a),sin(a)))
        }
    }
    init {
        val sign=listOf(-1f,1f)
        val phi=1.618034f
        when(n){
            2->{add(Y,.24f);add(Y*(-1f),.24f);ring(32,Y,0f)}
            3->{ring(3,X,0f);add(X,1.8f);add(X*(-1f),1.8f)}
            4->for(a in sign)for(b in sign)add(V(a,b,a*b))
            6->{add(Y);add(Z);add(X);add(X*(-1f));add(Z*(-1f));add(Y*(-1f))}
            8,20->{
                for(a in sign)for(b in sign)for(c in sign)add(V(a,b,c))
                if(n==20)for(a in sign)for(b in sign){
                    add(V(0f,a/phi,b*phi));add(V(a/phi,b*phi,0f));add(V(a*phi,0f,b/phi))
                }
            }
            10->{ring(5,Y,.56f);ring(5,Y,-.56f,.5f)}
            12->for(a in sign)for(b in sign){
                add(V(0f,a,b*phi));add(V(a,b*phi,0f));add(V(a*phi,0f,b))
            }
            else->if(barrel){
                // A rolling drum uses a sampled circular cross section. Its logical
                // numbered sectors are addressed by BigInteger, never a mesh index.
                ring(n,X,0f);add(X,1.18f);add(X*(-1f),1.18f)
            }else{
                // Intersect tangent planes with nearly even spherical spacing.
                for(i in 0 until n){
                    val y=(2f*i+1f)/n-1f
                    val a=i*2.3999632f
                    val r=sqrt(1-y*y)
                    add(V(cos(a)*r,y,sin(a)*r))
                }
            }
        }
        val raw=normals.indices.map(::polygon)
        val scale=when{cube->1f;barrel->.96f;n==2->1.18f;else->1.33f/raw.maxOf{row->row.maxOf{it.size}}}
        facets=raw.mapIndexed{i,row->
            val poly=row.map{it*scale}
            val center=poly.fold(ZERO){v,p->v+p}*(1f/poly.size)
            val radius=poly.indices.minOf{j->
                val a=poly[j]
                ((center-a) cross (poly[(j+1)%poly.size]-a).unit()).size
            }
            Facet(normals[i],poly,center,radius)
        }
        lettering=List(n){i->
            val r=aligned(i)
            val inv=Q(r.w,-r.x,-r.y,-r.z)
            inv.rotate(X) to inv.rotate(Z)
        }
        points=facets.flatMap{it.corners}.distinctBy{
            Triple((it.x*1000).roundToInt(),(it.y*1000).roundToInt(),(it.z*1000).roundToInt())
        }
    }
    private fun polygon(i:Int):List<V>{
        val normal=normals[i]
        val u=(normal cross if(abs(normal.y)>.9f)X else Y).unit()*9f
        val v=normal cross u
        val c=normal*offsets[i]
        var row=listOf(c-u-v,c+u-v,c+u+v,c-u+v)
        for(k in normals.indices)if(k!=i){
            val clipped=ArrayList<V>()
            var a=row.last()
            var da=(normals[k] dot a)-offsets[k]
            for(b in row){
                val db=(normals[k] dot b)-offsets[k]
                if((da>0)!=(db>0))clipped.add(a+(b-a)*(da/(da-db)))
                if(db<=0)clipped.add(b)
                da=db;a=b
            }
            row=clipped
        }
        return row.filterIndexed{j,p->(p-row[(j+1)%row.size]).size>.0001f}
    }
    fun highest(q:Q):Int{
        val up=Q(q.w,-q.x,-q.y,-q.z).rotate(Y)
        return (0 until n).maxBy{normals[it] dot up}
    }
    fun aligned(i:Int):Q{
        val up=Q.up(normals[i])
        if(cube||barrel||n==2||n==3)return up
        val f=facets[i]
        val a=up.rotate(f.corners.first()-f.center)
        return Q.turn(Y,atan2(a.z,a.x)+PI.toFloat()/2)*up
    }
    // Support point in world coordinates, including the rounded D6 corners.
    fun support(q:Q,dir:V):V{
        val d=Q(q.w,-q.x,-q.y,-q.z).rotate(dir)
        if(barrel){
            // Support of a regular N-gonal drum in O(1), including for N too
            // large to tessellate. Beyond angular precision the radius is continuous.
            val a=atan2(d.z.toDouble(),d.y.toDouble())
            val vertex=if(pitch>1e-15)(floor(a/pitch)+.5)*pitch else a
            val radius=.96/cos(pitch*.5)
            return q.rotate(V(1.1328f*sign(d.x),(radius*cos(vertex)).toFloat(),(radius*sin(vertex)).toFloat()))
        }
        if(cube)return q.rotate(V(sign(d.x),sign(d.y),sign(d.z))*.64f)+dir*.36f
        var best=points[0]
        var projection=best dot d
        for(v in points){
            val m=v dot d
            if(m>projection){best=v;projection=m}
        }
        return q.rotate(best)
    }
    fun height(q:Q) = -support(q,Y*(-1f)).y
}
