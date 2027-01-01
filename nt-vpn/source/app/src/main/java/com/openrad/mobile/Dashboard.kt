package com.openrad.mobile

import android.Manifest
import android.net.VpnService
import android.os.Build
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.*
import androidx.activity.enableEdgeToEdge
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.animation.*
import androidx.compose.animation.core.tween
import androidx.compose.foundation.*
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.*
import androidx.compose.foundation.shape.*
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.rounded.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.*
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.*
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.*
import androidx.compose.ui.semantics.*
import androidx.compose.ui.text.AnnotatedString
import androidx.compose.ui.text.font.*
import androidx.compose.ui.text.input.*
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.*
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.viewmodel.compose.viewModel
import com.openrad.mobile.model.*
import com.openrad.mobile.ui.OpenRadViewModel
import com.openrad.mobile.util.*
import kotlinx.coroutines.launch
import kotlin.math.*

import androidx.compose.material.icons.automirrored.rounded.ArrowBack
import androidx.compose.ui.draw.clip
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.geometry.Size

val colors: ColorScheme @Composable get() = MaterialTheme.colorScheme
val ink: Color @Composable get() = colors.onSurface
val dim: Color @Composable get() = colors.onSurfaceVariant
val accent: Color @Composable get() = colors.primary
val green: Color @Composable get() = if(isSystemInDarkTheme()) Color(0xff62ddbe) else Color(0xff006f5d)
val sea: Color @Composable get() = if(isSystemInDarkTheme()) Color(0xff97c7ff) else Color(0xff195db1)
val card: Color @Composable get() = if(isSystemInDarkTheme()) colors.surfaceContainer else colors.surfaceContainerLowest
val curve = CutCornerShape(8.dp)

@Composable
fun PhoneTheme(content:@Composable ()->Unit) {
    val dark=isSystemInDarkTheme()
    val context=LocalContext.current
    val scheme=if(Build.VERSION.SDK_INT>=31) {
        if(dark) dynamicDarkColorScheme(context) else dynamicLightColorScheme(context)
    } else if(dark) darkColorScheme(primary=Color(0xff98c9ff),onPrimary=Color(0xff00335f),
        surface=Color(0xff10151e),onSurface=Color(0xffeef3fb),surfaceContainer=Color(0xff1c2430),
        surfaceContainerHigh=Color(0xff273344),onSurfaceVariant=Color(0xffbbc8da),
        primaryContainer=Color(0xff193e67),onPrimaryContainer=Color(0xffcfe6ff))
    else lightColorScheme(primary=Color(0xff185c9f),onPrimary=Color.White,primaryContainer=Color(0xffdcecff),
        onPrimaryContainer=Color(0xff113557),surface=Color(0xfff0f4fa),surfaceContainer=Color(0xffe5ecf4),
        surfaceContainerLowest=Color.White,surfaceContainerHigh=Color(0xffe8eff7),
        onSurface=Color(0xff152238),onSurfaceVariant=Color(0xff45546a))
    MaterialTheme(colorScheme=scheme.copy(background=if(dark)lerp(Color(0xff111928),scheme.surface,.24f) else lerp(Color(0xfffffaf0),scheme.primary,.024f),
        onBackground=scheme.onSurface),
        typography=Typography(
            bodyLarge=androidx.compose.ui.text.TextStyle(fontFamily=pixelFont,fontSize=16.sp),
            bodyMedium=androidx.compose.ui.text.TextStyle(fontFamily=pixelFont,fontSize=14.sp),
            labelLarge=androidx.compose.ui.text.TextStyle(fontFamily=pixelFont,fontSize=15.sp,fontWeight=FontWeight.Bold),
            headlineSmall=androidx.compose.ui.text.TextStyle(fontFamily=pixelFont,fontSize=20.sp,fontWeight=FontWeight.Bold)),
        shapes=Shapes(small=CutCornerShape(4.dp),medium=CutCornerShape(6.dp),large=CutCornerShape(8.dp),extraLarge=CutCornerShape(10.dp)),content=content)
}

@Composable
fun Txt(t:String,modifier:Modifier=Modifier,c:Color=ink,sp:Int=16,bold:Boolean=false,lines:Int=2) {
    Text(t,modifier,fontFamily=pixelFont,color=c,fontSize=sp.sp,lineHeight=(sp*1.35).sp,letterSpacing=(-.25).sp,
        fontWeight=if(bold)FontWeight.Bold else FontWeight.Medium,overflow=TextOverflow.Ellipsis,maxLines=lines)
}

@Composable
fun Badge(icon:ImageVector,tint:Color=accent,side:Int=46) {
    Box(Modifier.size(side.dp).background(tint.copy(if(isSystemInDarkTheme()) .15f else .095f),CutCornerShape(6.dp)),
        contentAlignment=Alignment.Center) { Icon(icon,null,tint=tint,modifier=Modifier.size((side*.50).dp)) }
}

@Composable
fun TitleBar(page:String,name:String,back:()->Unit) {
    Row(Modifier.fillMaxWidth().heightIn(min=64.dp),verticalAlignment=Alignment.CenterVertically) {
        IconButton(back){Icon(Icons.AutoMirrored.Rounded.ArrowBack,"뒤로",tint=ink)}
        Txt(when(page) {"public"->"공개 네트워크";"peers"->name;"credits"->"오픈소스 라이선스";else->"설정"},
            Modifier.weight(1f).padding(horizontal=6.dp),sp=20,bold=true)
    }
}

@Composable
fun Home(modifier:Modifier,s:Snapshot,st:ConnectionStatus,cfg:AppSettings,online:Boolean,active:Boolean,
         busy:Boolean,issue:String?,toggle:()->Unit,copy:(String)->Unit,retry:()->Unit,
         command:(String)->Unit,select:(String)->Unit,settings:()->Unit) {
    val small=LocalConfiguration.current.screenHeightDp<780
    val session=st.phase==ConnectionPhase.CONNECTED
    val waiting=active&&!online&&s.interfaceError==null
    val status=when {
        online->"연결됨"
        session && s.interfaceError!=null ->"연결 오류"
        session ->"VPN 준비 중"
        active->"연결 중"
        st.phase==ConnectionPhase.ERROR->"연결 실패"
        else->"연결 안 됨"
    }
    val night=isSystemInDarkTheme()
    val fg=if(night)Color(0xfff6faff) else Color(0xff102643)
    val large=LocalDensity.current.fontScale>1.18f
    val short=LocalConfiguration.current.screenWidthDp<355 || large
    val scale=LocalDensity.current.fontScale
    val count=s.peers.count { it.state==PeerState.CONNECTED }
    LazyColumn(modifier,contentPadding=PaddingValues(bottom=24.dp)) {
        item("sky") {
            Box(Modifier.fillMaxWidth().aspectRatio(if(large || short)1.19f else 240f/176f).background(skyTop)) {
                SignalLandscape(Modifier.matchParentSize(),online,waiting,peers=count)
                CompositionLocalProvider(LocalDensity provides Density(LocalDensity.current.density,scale.coerceAtMost(1.14f))) {
                    Column(Modifier.align(Alignment.TopStart).padding(start=19.dp,top=if(short)7.dp else 10.dp).fillMaxWidth(.49f)) {
                        Txt("NT-VPN",c=fg,sp=if(short)22 else 26,bold=true,lines=1)
                        Row(Modifier.padding(top=if(short)5.dp else 9.dp),
                            verticalAlignment=Alignment.CenterVertically) {
                            val led=if(online)Color(0xff30e5a4) else if(waiting)Color(0xffffcb42) else Color(0xfffc6460)
                            Box(Modifier.size(10.dp).background(led).border(1.5.dp,Color(0xff172238)))
                            Crossfade(status,animationSpec=tween(170),label="연결 상태"){ label->
                                Txt(label,Modifier.padding(start=7.dp).semantics{liveRegion=LiveRegionMode.Polite},fg,if(short)16 else 18,true,1)
                            }
                        }
                        if(online) Row(Modifier.heightIn(min=48.dp).clickable {copy(s.vip.orEmpty())},
                            verticalAlignment=Alignment.CenterVertically) {
                            Txt(s.vip.orEmpty(),Modifier.weight(1f,false),fg,if(short)12 else 14,true,1)
                            Icon(Icons.Rounded.ContentCopy,"내 주소 복사",Modifier.padding(start=5.dp).size(15.dp),tint=fg)
                        } else Txt(cfg.nodeName,Modifier.padding(top=5.dp),fg.copy(.92f),14,false,1)
                    }
                    IconButton(settings,Modifier.align(Alignment.TopEnd).padding(top=6.dp,end=6.dp).semantics{contentDescription="설정"}) {
                        PixelIcon("gear",23,fg)
                    }
                }
            }
            HorizontalDivider(color=keyInk,thickness=2.dp)
            Row(Modifier.fillMaxWidth().padding(vertical=if(small)12.dp else 16.dp),verticalAlignment=Alignment.CenterVertically) {
                Box(Modifier.weight(1f),contentAlignment=Alignment.Center) {
                    StreamMeter(if(online)formatBytes(s.traffic.receivedBytes,false) else "—",green,true,online)
                }
                VerticalDivider(Modifier.height(33.dp),color=gridLine)
                Box(Modifier.weight(1f),contentAlignment=Alignment.Center) {
                    StreamMeter(if(online)formatBytes(s.traffic.sentBytes,false) else "—",sea,false,online)
                }
            }
            KeyButton(online,waiting,active,toggle)
            if(issue!=null) {
                Row(Modifier.fillMaxWidth().padding(horizontal=20.dp,vertical=8.dp),verticalAlignment=Alignment.CenterVertically){
                    Icon(Icons.Rounded.ErrorOutline,null,tint=colors.error)
                    Txt(issue,Modifier.weight(1f).padding(start=10.dp),colors.error,14,lines=6)
                    if(session) TextButton(retry){Text("재시도")}
                }
            }
        }
        if(online && s.networks.isNotEmpty()) {
            item {Section("내 네트워크",s.networks.size)}
            items(s.networks,key={it.networkId}) { n->
                val linked=s.peers.count{n.networkId in it.networkIds && it.state==PeerState.CONNECTED}
                PageIn(Modifier.fillMaxWidth().padding(horizontal=19.dp,vertical=4.dp),n.networkId) {
                    PanelRow(n.name,if(n.pendingApproval)"승인 대기" else "온라인 "+linked+"대",Icons.Rounded.Lan,
                        if(linked>0)green else accent) {select(n.networkId)}
                }
            }
        }
        item {
            Section(if(online&&s.networks.isNotEmpty()) "네트워크 추가" else "네트워크")
            Column(Modifier.padding(horizontal=20.dp)) {
                val enable=!busy && (!active||online)
                ActionRow("네트워크 참가","plug",enable){command("join")}
                ActionRow("새 네트워크 만들기","create",enable){command("create")}
                ActionRow("공개 네트워크","world",enable){command("public")}
            }
        }
    }
}

@Composable
fun Section(t:String,num:Int?=null) {
    Row(Modifier.fillMaxWidth().padding(horizontal=20.dp).padding(top=21.dp,bottom=6.dp),verticalAlignment=Alignment.CenterVertically) {
        Txt(t,c=dim,sp=14,bold=true)
        if(num!=null) Txt(num.toString(),Modifier.padding(start=8.dp),accent,14,true)
        Spacer(Modifier.width(12.dp))
        val line=gridLine
        Canvas(Modifier.weight(1f).height(5.dp)) {
            val u=1.dp.toPx()
            drawRect(line,Offset.Zero,Size(size.width,u));drawRect(line,Offset(0f,3*u),Size(size.width,u))
        }
    }
}

@Composable
fun Rule(start:Int=0) {
    HorizontalDivider(Modifier.padding(start=start.dp),color=gridLine)
}

@Composable
fun ActionRow(title:String,icon:String,enabled:Boolean,click:()->Unit) {
    Row(Modifier.fillMaxWidth().clickable(enabled=enabled,role=Role.Button,onClick=click)
        .heightIn(min=if(LocalConfiguration.current.screenHeightDp<780)61.dp else 68.dp)
        .padding(vertical=8.dp,horizontal=2.dp),verticalAlignment=Alignment.CenterVertically) {
        PixelIcon(icon,30)
        Txt(title,Modifier.weight(1f).padding(horizontal=15.dp),if(enabled)ink else dim,16,true)
        Icon(Icons.Rounded.ChevronRight,null,tint=dim)
    }
    Rule()
}

@Composable
fun PanelRow(title:String,detail:String,ic:ImageVector,tint:Color=accent,copy:Boolean=false,click:()->Unit) {
    Surface(click,shape=curve,color=card,modifier=Modifier.fillMaxWidth(),border=BorderStroke(1.dp,gridLine)) {
        Row(Modifier.padding(15.dp),verticalAlignment=Alignment.CenterVertically){
            when(ic) {
                Icons.Rounded.PhoneAndroid -> PixelIcon("phone",29)
                Icons.Rounded.Lan -> PixelIcon("plug",29)
                else -> PixelIcon("book",29,tint)
            }
            Column(Modifier.weight(1f).padding(horizontal=14.dp)){
                Txt(title,bold=true)
                AnimatedContent(detail,transitionSpec={fadeIn() togetherWith fadeOut()},label="기기 상태") {
                    Txt(it,Modifier.padding(top=4.dp),dim,14)
                }
            }
            Icon(if(copy) Icons.Rounded.ContentCopy else Icons.Rounded.ChevronRight,if(copy)"주소 복사" else null,tint=dim)
        }
    }
}
