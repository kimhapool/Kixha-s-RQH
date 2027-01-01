package com.openrad.mobile

import androidx.compose.animation.*
import androidx.compose.animation.core.*
import androidx.compose.foundation.*
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.interaction.collectIsPressedAsState
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.draw.*
import androidx.compose.ui.geometry.*
import androidx.compose.ui.graphics.*
import androidx.compose.ui.semantics.*
import androidx.compose.ui.text.font.*
import androidx.compose.ui.unit.*
import kotlin.math.*

val pixelFont=FontFamily(Font(R.font.galmuri),Font(R.font.galmuri_bold,FontWeight.Bold))
val gridLine:Color @Composable get()=ink.copy(.20f)
val keyInk=Color(0xff101c32)
val skyTop:Color @Composable get()=if(isSystemInDarkTheme())Color(0xff121940) else Color(0xff7bcafb)
private val glyphs=mapOf(
    "phone" to listOf(
        "....########....","...#********#...","...#*######*#...","...#*#++++#*#...",
        "...#*#+***#*#...","...#*#+++*#*#...","...#*#=+++#*#...","...#*#==++#*#...",
        "...#*#====#*#...","...#*#====#*#...","...#*#xxxx#*#...","...#*######*#...",
        "...#********#...","...#***##***#...","...#********#...","....########...."),
    "book" to listOf(
        "................","..############..",".#xxxxxxxxxxxx#.",".#x#x*********#.",
        ".#x#x*********#.",".#x#x**====***#.",".#x#x*********#.",".#x#x**=====**#.",
        ".#x#x*********#.",".#x#x**===****#.",".#x#x*********#.",".#x#xxxxxxxxxx#.",
        ".#x###########..",".#************#.","..############..","................"),
    "plug" to listOf(
        "................","..###########...",".#***********#..",".#*=========*#..",
        ".#*==+++++==*#..",".#*======#==*#..",".#*=====#x#=*#..",".#*======#x#####",
        ".#*======#xxxxx#",".#*******#x#####","..#######x#.....","......##.#......",
        ".....#++#.......","...#######......","...#*****#......","...#######......"),
    "create" to listOf(
        "................","....######......","...#******#.....","..#*======*#....",
        ".#*==++++==*#...",".#*========*#...",".#*+######+*#...",".#*+#****#+*#...",
        ".#*+#****#####..",".#*+#***#xx#....",".#*+####xx####..",".#*====#xxxxxx#.",
        ".#******##xx##..","..######.#xx#...",".........####...","................"),
    "world" to listOf(
        ".....######.....","...##**=+++##...","..#x***=+++++#..",".#xxx*=++xxx+=#.",
        ".#xx*=++xxxxx+#.","#++==++xx===x++#","#=+++++xxx===++#","#==+++++xxx===+#",
        "#+xxx++++xx====#","#xxxxx+++=x====#","#=xxx+++++=====#",".#=xx++++=====#.",
        ".#==x+++=====+#.","..#==++======#..","...##======##...",".....######....."),
    "gear" to listOf(
        "......####......","......####......","..##..####..##..",".##############.",
        "..############..","...###....###...","#####......#####","#####......#####",
        "#####......#####","#####......#####","...###....###...","..############..",
        ".##############.","..##..####..##..","......####......","......####......"),
    "power" to listOf(
        ".......##.......",".......##.......","...##..##..##...","..###..##..###..",
        ".###...##...###.",".##....##....##.","##.....##.....##","##.....##.....##",
        "##............##","##............##",".##..........##.",".###........###.",
        "..###......###..","...####..####...",".....######.....","................")
)
@Composable
fun PixelIcon(name:String,side:Int,tint:Color=ink) {
    val image=glyphs.getValue(name)
    val dark=isSystemInDarkTheme()
    Canvas(Modifier.size(side.dp)){
        val u=size.width/16
        image.forEachIndexed { y,line -> line.forEachIndexed { x,ch ->
            val color=when(ch){
                '#'->if(name=="power"||name=="gear")tint else if(dark) Color(0xffbaccef) else keyInk
                '*'->Color(0xfffff6da)
                '='->if(name=="create") Color(0xffd57851) else Color(0xff3d67aa)
                '+'->if(name=="create") Color(0xffffcd66) else Color(0xff6fc6fb)
                'x'->if(name=="plug") Color(0xffffba40) else Color(0xff4ad598)
                else->Color.Transparent
            }
            if(ch!='.')drawRect(color,Offset(round(x*u),round(y*u)),Size(round((x+1)*u)-round(x*u),round((y+1)*u)-round(y*u)))
        }}
    }
}

@Composable
fun KeyButton(on:Boolean,waiting:Boolean,active:Boolean,click:()->Unit) {
    val press=remember{MutableInteractionSource()}
    val pressed by press.collectIsPressedAsState()
    val lift by animateDpAsState(if(pressed)4.dp else 0.dp,tween(if(pressed)44 else 128),label="키 눌림")
    val fill by animateColorAsState(if(waiting) Color(0xff94d8ff) else if(on)Color(0xff5de1b5) else Color(0xffffc951),
        tween(230),label="키 색")
    val shape=androidx.compose.foundation.shape.CutCornerShape(6.dp)
    val frame=if(isSystemInDarkTheme()) Color(0xff050910) else keyInk
    Box(Modifier.fillMaxWidth().padding(horizontal=19.dp).padding(top=2.dp,bottom=3.dp)
        .clickable(interactionSource=press,indication=null,role=Role.Button,onClick=click)
        .background(frame,shape).padding(bottom=5.dp)){
        Row(Modifier.fillMaxWidth().offset { IntOffset(0,lift.roundToPx()) }.clip(shape).background(fill)
            .border(2.dp,frame,shape).drawWithContent {
                drawContent()
                val u=1.dp.toPx()
                drawLine(Color.White.copy(.57f),Offset(7*u,3*u),Offset(size.width-7*u,3*u),2*u)
                drawLine(frame.copy(.28f),Offset(7*u,size.height-4*u),Offset(size.width-7*u,size.height-4*u),4*u)
                for(x in listOf(18*u,size.width-18*u)) {
                    drawRect(frame.copy(.6f),Offset(x-2*u,center.y-2*u),Size(4*u,4*u))
                    drawRect(Color.White.copy(.58f),Offset(x-2*u,center.y+2*u),Size(4*u,u))
                }
            }.heightIn(min=58.dp).padding(vertical=9.dp,horizontal=28.dp),
            horizontalArrangement=Arrangement.Center,verticalAlignment=Alignment.CenterVertically) {
            if(waiting) Scanning(keyInk) else PixelIcon("power",21,keyInk)
            AnimatedContent(if(on)"연결 해제" else if(active)"취소" else "연결하기",
                transitionSpec={ (slideInVertically {it/2}+fadeIn()) togetherWith (slideOutVertically {-it/2}+fadeOut()) },
                label="키 동작") { Txt(it,Modifier.padding(start=12.dp),keyInk,19,true) }
        }
    }
}

@Composable
fun Scanning(tint:Color) {
    val phase=rememberInfiniteTransition(label="검색").animateFloat(0f,6.28318f,
        infiniteRepeatable(tween(950,easing=LinearEasing)),label="수신 감도")
    Canvas(Modifier.size(22.dp)) {
        val dx=size.width/9f
        for(i in 0..4) {
            val h=dx*(2+(sin(phase.value-i*.96f)*3+3).roundToInt())
            drawRect(tint,Offset(i*dx*2,(size.height-h)*.5f),Size(dx*1.36f,h))
        }
    }
}

@Composable
fun StreamMeter(value:String,tint:Color,inbound:Boolean,online:Boolean) {
    val k=remember { Animatable(1f) }
    LaunchedEffect(value){ if(online){k.snapTo(0f);k.animateTo(1f,tween(440))} }
    Row(horizontalArrangement=Arrangement.Center,verticalAlignment=Alignment.CenterVertically) {
        Canvas(Modifier.size(20.dp)) {
            val u=size.width/11
            val y=if(inbound)1f else -1f
            val cy=center.y+sin(k.value*6.28f)*u*1.3f*y
            drawRect(tint,Offset(4*u,cy+if(inbound)-5*u else -3*u),Size(3*u,8*u))
            for(i in 0..4)drawRect(tint,Offset(i*u,cy+i*y*u),Size((11-2*i)*u,1.1f*u))
        }
        Spacer(Modifier.width(9.dp))
        Column {
            Txt(if(inbound)"수신" else "송신",c=dim,sp=13)
            Txt(value,sp=17,bold=true)
        }
    }
}

@Composable
fun PageIn(modifier:Modifier,route:String,children:@Composable ()->Unit){
    val progress=remember(route){Animatable(0f)}
    LaunchedEffect(route){progress.animateTo(1f,tween(240,easing=LinearOutSlowInEasing))}
    Box(modifier.graphicsLayer{alpha=progress.value;translationY=(1-progress.value)*14.dp.toPx()}){children()}
}

@Composable
fun PixelSwitch(on:Boolean) {
    val offset by animateFloatAsState(if(on)1f else 0f,tween(175),label="슬라이더")
    val color by animateColorAsState(if(on)accent else dim.copy(.30f),label="스위치")
    val stroke=if(isSystemInDarkTheme())Color(0xff0b0d17) else keyInk
    Canvas(Modifier.size(48.dp,27.dp)){
        val u=size.width/48f
        fun tile(x:Float,y:Int,w:Int,h:Int,c:Color){
            drawRect(c,Offset((x+3)*u,y*u),Size((w-6)*u,h*u))
            drawRect(c,Offset(x*u,(y+3)*u),Size(w*u,(h-6)*u))
        }
        tile(0f,0,48,27,stroke)
        tile(2f,2,44,23,color)
        val x=2f+offset*21f
        tile(x,2,23,23,stroke)
        tile(x+2,4,19,19,Color(0xffb3bad1))
        tile(x+2,4,19,16,Color(0xfffff9e9))
        for(i in 0..1)drawRect(stroke.copy(.54f),Offset((x+8+5*i)*u,9*u),Size(2*u,7*u))
    }
}
