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
    @Volatile private var frame=Scene(listOf(Shot(Pose.initial)),0f,0xff2a2d32.toInt(),1f,0f,0f,0f,3.5f)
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
        val rows=(n+cols-1)/cols
        val tile=px/cols
        val span=if(n==1)scene.span else 2.94f
        set("width",tile.toFloat())
        set("span",span)
        for((i,v) in scene.shots.withIndex()){
            val row=i/cols
            val width=minOf(n-row*cols,cols)
            val x=(px-tile*width)/2+(i%cols)*tile
            val y=(px-tile*rows)/2+(rows-1-row)*tile
            glViewport(x,y,tile,tile)
            glUniform2f(loc("tile"),x.toFloat(),y.toFloat())
            val tilt=.37f*v.zoom
            val scale=(1f-.227f*v.zoom)*(1f-.03f*scene.press)
            val travel=if(n==1) .86f else .44f
            glUniformMatrix3fv(loc("rot"),1,false,v.pose.columns(),0)
            glUniform2f(loc("offset"),v.x*travel,(v.z-(v.y-1f)*sin(tilt)*scale)*travel)
            set("height",v.y)
            set("tilt",tilt)
            set("scale",scale)
            val six=v.pose.r[4]<-.9999f
            set("amber",if(six)scene.amber else 0f)
            set("halo",if(six)scene.halo else 0f)
            glDrawArrays(GL_TRIANGLES,0,3)
        }
    }
}
