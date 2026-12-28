package com.kixha.tumblo

import android.content.Context
import android.opengl.GLES30.*
import android.opengl.GLSurfaceView
import javax.microedition.khronos.egl.EGLConfig
import javax.microedition.khronos.opengles.GL10
import kotlin.math.sin

internal data class Scene(val shots: List<Shot>, val light: Float, val paper:Int, val idle:Float, val amber:Float, val halo:Float, val press:Float, val span:Float)

internal class DieView(context: Context) : GLSurfaceView(context), GLSurfaceView.Renderer {
    private val fragment = context.assets.open("die.frag").bufferedReader().use {it.readText()}
    private val vertex = """#version 300 es
        void main() {
            gl_Position=vec4(gl_VertexID==1?3.:-1.,gl_VertexID==2?3.:-1.,0.,1.);
        }
    """.trimIndent()
    @Volatile private var frame=Scene(listOf(Shot(Q(),0f,0f,1f,0f,java.math.BigInteger.ZERO)),0f,0xff2a2d32.toInt(),1f,0f,0f,0f,3.5f)
    private var px=1
    private var program=0
    private val uniforms=HashMap<String,Int>()
    init {
        setEGLContextClientVersion(3)
        setEGLConfigChooser(8,8,8,0,0,0)
        preserveEGLContextOnPause=true
        setRenderer(this)
        renderMode=RENDERMODE_WHEN_DIRTY
        importantForAccessibility=IMPORTANT_FOR_ACCESSIBILITY_NO
    }
    fun present(scene:Scene) {
        frame=scene
        requestRender()
    }
    override fun onSurfaceCreated(gl:GL10?,config:EGLConfig?) {
        program=glCreateProgram()
        for ((type,source) in listOf(GL_VERTEX_SHADER to vertex,GL_FRAGMENT_SHADER to fragment)) {
            val id=glCreateShader(type)
            glShaderSource(id,source)
            glCompileShader(id)
            val ok=IntArray(1)
            glGetShaderiv(id,GL_COMPILE_STATUS,ok,0)
            check(ok[0]!=0){glGetShaderInfoLog(id)}
            glAttachShader(program,id)
            glDeleteShader(id)
        }
        glLinkProgram(program)
        val ok=IntArray(1)
        glGetProgramiv(program,GL_LINK_STATUS,ok,0)
        check(ok[0]!=0){glGetProgramInfoLog(program)}
        glUseProgram(program)
        uniforms.clear()
        glDisable(GL_DEPTH_TEST)
        glDisable(GL_DITHER)
        glEnable(GL_BLEND)
        glBlendFuncSeparate(GL_SRC_ALPHA,GL_ONE_MINUS_SRC_ALPHA,GL_ONE,GL_ONE_MINUS_SRC_ALPHA)
    }
    override fun onSurfaceChanged(gl:GL10?, w:Int,h:Int) {
        px=w
        glViewport(0,0,w,h)
    }
    override fun onDrawFrame(gl:GL10?) {
        val scene=frame
        fun loc(key:String)=uniforms.getOrPut(key){glGetUniformLocation(program,key)}
        fun set(key:String,a:Float)=glUniform1f(loc(key),a)
        val rgb=scene.paper
        val r=((rgb shr 16) and 255)/255f
        val g=((rgb shr 8) and 255)/255f
        val b=(rgb and 255)/255f
        glClearColor(r,g,b,1f)
        glClear(GL_COLOR_BUFFER_BIT)
        glUniform3f(loc("paper"),r,g,b)
        set("idle",scene.idle)
        set("whiteMode",scene.light)
        val n=scene.shots.size
        val cols=when(n){1->1;in 2..4->2;else->3}
        val base=if(n==1)scene.span else 2.94f
        val unit=px/(cols*base)
        for(v in scene.shots.sortedBy { it.y+.24f*it.z }){
            val u=unit*(1f-(if(n==1).31f else .19f)*v.zoom)
            val tilt=.285f*v.zoom
            val tile=(u*4.6f).toInt()
            val x=(px*.5f+u*v.x-tile*.5f).toInt()
            val y=(px*.5f-u*(v.z-(v.y-1f)*sin(tilt))-tile*.5f).toInt()
            glViewport(x,y,tile,tile)
            set("width",tile.toFloat())
            set("span",4.6f)
            glUniform2f(loc("tile"),x.toFloat(),y.toFloat())
            glUniformMatrix3fv(loc("rot"),1,false,v.pose.columns(),0)
            glUniform2f(loc("offset"),0f,0f)
            set("height",v.y)
            set("tilt",tilt)
            set("scale",1f-.03f*scene.press)
            val six=v.value.toInt()==6
            set("amber",if(six)scene.amber else 0f)
            set("halo",if(six)scene.halo else 0f)
            glDrawArrays(GL_TRIANGLES,0,3)
        }
    }
}
