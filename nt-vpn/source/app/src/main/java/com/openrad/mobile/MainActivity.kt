package com.openrad.mobile

import android.Manifest
import android.net.VpnService
import android.os.Build
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.*
import androidx.activity.enableEdgeToEdge
import androidx.activity.SystemBarStyle
import androidx.compose.material.icons.automirrored.rounded.ArrowBack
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

class MainActivity : ComponentActivity() {
    private lateinit var vm: OpenRadViewModel
    private var denied by mutableStateOf(false)
    private val consent = registerForActivityResult(ActivityResultContracts.StartActivityForResult()) {
        if (it.resultCode == RESULT_OK && VpnService.prepare(this) == null) vm.connect()
        else denied = true
    }
    private fun prepareVpn() {
        denied = false
        runCatching { VpnService.prepare(this)?.let { consent.launch(it) } ?: vm.connect() }
            .onFailure { denied = true }
    }
    private val notifications = registerForActivityResult(ActivityResultContracts.RequestPermission()) { prepareVpn() }
    private fun request() {
        val prefs = getSharedPreferences("permissions", MODE_PRIVATE)
        if (Build.VERSION.SDK_INT >= 33 && !prefs.getBoolean("asked", false) &&
            checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS) != android.content.pm.PackageManager.PERMISSION_GRANTED) {
            prefs.edit().putBoolean("asked", true).apply()
            notifications.launch(Manifest.permission.POST_NOTIFICATIONS)
        } else prepareVpn()
    }
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge(statusBarStyle = SystemBarStyle.dark(android.graphics.Color.TRANSPARENT), navigationBarStyle = SystemBarStyle.dark(android.graphics.Color.TRANSPARENT))
        setContent {
            vm = viewModel(factory = OpenRadViewModel.factory(application))
            LaunchedEffect(Unit) {
                if (savedInstanceState == null && vm.settings.value.autoConnect && vm.status.value.phase == ConnectionPhase.IDLE &&
                    VpnService.prepare(this@MainActivity) == null) vm.connect()
            }
            MaterialTheme(colorScheme = darkColorScheme(primary = blue, onPrimary = bg, background = bg,
                surface = panel, surfaceContainerHigh = panel, onSurface = white, onBackground = white,
                onSurfaceVariant = muted, outline = muted, error = warning)) {
                Dashboard(vm, denied, ::request)
            }
        }
    }
}

val bg = Color(0xff0b111c)
val panel = Color(0xff151f2f)
val edge = Color(0xff283649)
val muted = Color(0xffa1b2cb)
val white = Color(0xfff2f6ff)
val blue = Color(0xff86b8ff)
val mint = Color(0xff61ebc7)
val warning = Color(0xffff998e)
val radius = RoundedCornerShape(18.dp)

@Composable
fun Label(t:String, modifier:Modifier = Modifier, color:Color = white, size:Int = 16, bold:Boolean=false, lines:Int=2) {
    Text(t, modifier, color, size.sp, fontWeight=if(bold) FontWeight.Bold else FontWeight.Medium,
        maxLines=lines, overflow=TextOverflow.Ellipsis, lineHeight=(size*1.36).sp)
}

@Composable
fun Dashboard(vm: OpenRadViewModel, denied:Boolean, request:()->Unit) {
    val s by vm.snapshot.collectAsStateWithLifecycle()
    val st by vm.status.collectAsStateWithLifecycle()
    val cfg by vm.settings.collectAsStateWithLifecycle()
    val events by vm.activity.collectAsStateWithLifecycle()
    val session = st.phase == ConnectionPhase.CONNECTED
    val online = session && s.interfaceReady && s.vip != null
    val compact = LocalConfiguration.current.screenHeightDp <= 790
    val active = session || st.phase in listOf(ConnectionPhase.PROVISIONING,ConnectionPhase.CONNECTING)
    var page by rememberSaveable { mutableStateOf("home") }
    var dialog by rememberSaveable { mutableStateOf("") }
    var selected by rememberSaveable { mutableStateOf("") }
    var busy by remember { mutableStateOf(false) }
    val snack = remember { SnackbarHostState() }
    val scope = rememberCoroutineScope()
    var lastEvent by rememberSaveable { mutableLongStateOf(events.firstOrNull()?.id ?: -1L) }
    LaunchedEffect(events.firstOrNull()?.id) {
        val event = events.firstOrNull() ?: return@LaunchedEffect
        if (lastEvent == event.id) return@LaunchedEffect
        lastEvent = event.id
        if (!active && event.text.contains("TCP stream closed") && st.phase!=ConnectionPhase.ERROR) return@LaunchedEffect
        if (event.isError || event.text.any { it in '가'..'힣' }) {
            snack.currentSnackbarData?.dismiss()
            snack.showSnackbar(messageKo(event.text),duration=SnackbarDuration.Short)
        }
    }
    val network = s.networks.find { it.networkId == selected }
    LaunchedEffect(online,network,page) {
        if (!online && page in listOf("public","peers") || page=="peers" && network == null) page = "home"
        if (!online && dialog in listOf("join","create","leave","delete")) dialog = ""
    }
    fun back() { page=if(page=="credits") "settings" else "home" }
    BackHandler(page!="home") { back() }
    val clip = LocalClipboardManager.current
    fun copy(ip:String) {
        clip.setText(AnnotatedString(ip))
        if (Build.VERSION.SDK_INT < 33) scope.launch { snack.showSnackbar("주소를 복사했습니다.") }
    }
    fun submit(job:kotlinx.coroutines.Job) {
        busy=true
        scope.launch { job.join(); busy=false }
    }
    Scaffold(containerColor=bg, snackbarHost={SnackbarHost(snack)}, contentWindowInsets=WindowInsets.safeDrawing) { padding ->
        Column(Modifier.padding(padding).fillMaxSize().imePadding(),horizontalAlignment=Alignment.CenterHorizontally) {
            Row(Modifier.widthIn(max=620.dp).fillMaxWidth().heightIn(min=68.dp).padding(horizontal=14.dp),
                verticalAlignment=Alignment.CenterVertically) {
                if(page=="home") {
                    Canvas(Modifier.padding(start=8.dp,end=10.dp).size(30.dp)) {
                        val z=size.width/56
                        fun bar(c:Color,a:Int,b:Int,x:Int,y:Int) = drawLine(c,Offset(a*z,b*z),Offset(x*z,y*z),10*z)
                        bar(blue,6,51,6,5); bar(blue,6,8,39,48); bar(blue,39,51,39,5)
                        bar(mint,21,10,56,10)
                    }
                    Label("NT-VPN",Modifier.weight(1f),size=23,bold=true)
                    IconButton(onClick={page="settings"}) { Icon(Icons.Rounded.Settings,"설정",tint=muted) }
                } else {
                    IconButton(onClick={back()}) { Icon(Icons.AutoMirrored.Rounded.ArrowBack,"뒤로") }
                    Label(when(page) {"public"->"공개 네트워크";"peers"->network?.name.orEmpty()
                        "credits"->"오픈소스 라이선스";else->"설정"},Modifier.weight(1f),size=20,bold=true)
                }
            }
            if(busy) LinearProgressIndicator(Modifier.fillMaxWidth())
            val modifier=Modifier.widthIn(max=620.dp).fillMaxWidth().weight(1f).padding(horizontal=22.dp)
            when(page) {
                "home" -> LazyColumn(modifier,contentPadding=PaddingValues(bottom=24.dp)) {
                    item {
                        Column(Modifier.fillMaxWidth(),horizontalAlignment=Alignment.CenterHorizontally) {
                            val status = when {
                                online -> "연결됨"
                                session && s.interfaceError!=null -> "인터페이스 오류"
                                session -> "VPN 준비 중"
                                active -> "연결 중"
                                st.phase==ConnectionPhase.ERROR -> "연결 실패"
                                else -> "연결 안 됨"
                            }
                            val action = if(online) "연결 해제" else if(active) "취소" else "연결"
                            Spacer(Modifier.height(12.dp))
                            Dial(online, active && !session, action) { if(active) vm.disconnect() else request() }
                            Spacer(Modifier.height(10.dp))
                            Label(status,Modifier.semantics { liveRegion=LiveRegionMode.Polite },if(online) mint else white,26,true)
                            if(online) {
                                Row(Modifier.heightIn(min=48.dp).clickable { copy(s.vip.orEmpty()) }.padding(horizontal=10.dp),
                                    verticalAlignment=Alignment.CenterVertically) {
                                    Text(s.vip.orEmpty(),color=muted,fontSize=16.sp,fontFamily=FontFamily.Monospace)
                                    Icon(Icons.Rounded.ContentCopy,"내 주소 복사",Modifier.padding(start=8.dp).size(16.dp),tint=muted)
                                }
                            } else Label(cfg.nodeName,Modifier.padding(vertical=12.dp),muted,15)
                            val issue = when {
                                denied -> "VPN 권한이 필요합니다. 연결을 눌러 다시 승인하세요."
                                st.phase==ConnectionPhase.ERROR -> messageKo(st.message)
                                session -> s.interfaceError
                                else -> null
                            }
                            if(!issue.isNullOrBlank()) Label(issue,color=warning,size=14,lines=5)
                            if(session && s.interfaceError!=null) TextButton(onClick={vm.retryInterface()}) {Text("인터페이스 재시도")}
                            Spacer(Modifier.height(12.dp))
                            Row(Modifier.fillMaxWidth().background(panel,radius).padding(vertical=18.dp),verticalAlignment=Alignment.CenterVertically) {
                                Stat("수신",if(online) formatBytes(s.traffic.receivedBytes,false) else "—",Icons.Rounded.SouthWest,mint)
                                VerticalDivider(Modifier.height(36.dp),color=edge)
                                Stat("송신",if(online) formatBytes(s.traffic.sentBytes,false) else "—",Icons.Rounded.NorthEast,blue)
                            }
                        }
                        Row(Modifier.fillMaxWidth().padding(top=if(compact) 10.dp else 24.dp,bottom=8.dp),verticalAlignment=Alignment.CenterVertically) {
                            Label("내 네트워크",Modifier.weight(1f),size=19,bold=true)
                            TextButton(onClick={page="public"},enabled=online) { Text("공개 목록",fontWeight=FontWeight.SemiBold) }
                        }
                    }
                    if(!online || s.networks.isEmpty()) item {
                        Row(Modifier.fillMaxWidth().padding(vertical=if(compact) 8.dp else 18.dp),horizontalArrangement=Arrangement.Center,
                            verticalAlignment=Alignment.CenterVertically) {
                            Icon(Icons.Rounded.Hub,null,Modifier.size(20.dp),tint=muted)
                            Label(if(online) "참가한 네트워크 없음" else "오프라인",Modifier.padding(start=9.dp),muted,15)
                        }
                    }
                    if(online) items(s.networks,key={it.networkId}) { n ->
                        ListEntry(n.name, if(n.pendingApproval) "승인 대기" else "온라인 "+s.peers.count{n.networkId in it.networkIds && it.state==PeerState.CONNECTED}+"대",
                            Icons.Rounded.Lan) { selected=n.networkId; page="peers" }
                    }
                    item {
                        Row(Modifier.padding(top=if(compact) 8.dp else 16.dp),horizontalArrangement=Arrangement.spacedBy(12.dp)) {
                            OutlinedButton({dialog="create"},Modifier.weight(1f).heightIn(min=54.dp),enabled=online&&!busy,shape=radius) { Text("만들기",fontSize=16.sp) }
                            Button({dialog="join"},Modifier.weight(1f).heightIn(min=54.dp),enabled=online&&!busy,shape=radius) { Text("참가하기",fontSize=16.sp,fontWeight=FontWeight.Bold) }
                        }
                    }
                }
                "public" -> Catalog(modifier,vm,busy) { submit(vm.joinPublic(it)) }
                "peers" -> network?.let { n ->
                    Peers(modifier,n,s,vm,::copy) {dialog=it}
                }
                "settings" -> Preferences(modifier,cfg,vm,active,{dialog=it},{page="credits"})
                "credits" -> {
                    val context=LocalContext.current
                    val license=remember {context.assets.open("OpenRad-LICENSE.txt").bufferedReader().use {it.readText()} }
                    Column(modifier.verticalScroll(rememberScrollState()).padding(bottom=32.dp)) {
                        Label("OpenRad",size=20,bold=true)
                        Label("github.com/gringoestrangeiro/openrad",Modifier.padding(vertical=12.dp),blue,14)
                        Text(license,color=muted,fontSize=15.sp)
                    }
                }
            }
        }
    }
    when(dialog) {
        "join","create","name" -> Form(dialog,cfg.nodeName,{dialog=""}) {name,pwd->
            val job=when(dialog) {
                "create" -> vm.createPrivate(name,pwd)
                "name" -> vm.saveSettings(cfg.copy(nodeName=name))
                else -> vm.joinPrivate(name,pwd)
            }
            submit(job)
            dialog=""
        }
        "delete","leave","reset" -> {
            val reset=dialog=="reset"
            val del=dialog=="delete"
            AlertDialog(onDismissRequest={dialog=""},title={Text(if(reset)"기기 등록 초기화" else if(del)"네트워크 삭제" else "네트워크 나가기")},
                text={Text(when {reset->"현재 VPN 주소와 참가 기록을 복구할 수 없습니다. 초기화할까요?"
                    del->network?.name.orEmpty()+" 네트워크를 모든 멤버에게서 삭제할까요?"
                    else->network?.name.orEmpty()+"에서 나갈까요?"})},
                confirmButton={TextButton(onClick={
                    if(reset) {if(!active) submit(vm.resetIdentity())}
                    else network?.let {submit(if(del) vm.deleteNetwork(it.networkId) else vm.leaveNetwork(it.networkId))}
                    dialog=""
                }) {Text(if(reset)"초기화" else if(del)"삭제" else "나가기",color=warning)}},
                dismissButton={TextButton({dialog=""}){Text("취소")}})
        }
    }
}

@Composable
fun Dial(online:Boolean,waiting:Boolean,action:String,click:()->Unit) {
    val color by animateColorAsState(if(online) mint else blue,tween(180),label="connection")
    val dim=when {
        LocalConfiguration.current.screenHeightDp <= 700 -> 150.dp
        LocalConfiguration.current.screenHeightDp <= 790 -> 174.dp
        else -> 228.dp
    }
    Box(Modifier.size(dim),contentAlignment=Alignment.Center) {
        Canvas(Modifier.fillMaxSize()) {
            val r=size.minDimension/2
            drawCircle(Brush.radialGradient(listOf(color.copy(.19f),color.copy(.035f)),radius=r))
            repeat(72) { i ->
                val a=PI*i/36
                val d=Offset(cos(a).toFloat(),sin(a).toFloat())
                drawLine(color.copy(if(i%6==0) .84f else .31f), center+d*(r*(if(i%6==0).89f else .925f)),center+d*(r*.97f),1.6.dp.toPx(),StrokeCap.Round)
            }
            drawCircle(color.copy(.23f),r*.78f,style=Stroke(1.dp.toPx()))
        }
        if(waiting) CircularProgressIndicator(Modifier.fillMaxSize(.79f),color=color,strokeWidth=3.dp)
        Surface(onClick=click,shape=CircleShape,color=color,contentColor=bg,modifier=Modifier.fillMaxSize(.68f)) {
            Column(verticalArrangement=Arrangement.Center,horizontalAlignment=Alignment.CenterHorizontally) {
                Icon(Icons.Rounded.PowerSettingsNew,null,Modifier.size(if(dim<190.dp) 36.dp else 50.dp))
                Label(action,Modifier.padding(top=4.dp),bg,if(dim<190.dp) 14 else 16,true)
            }
        }
    }
}

@Composable
fun RowScope.Stat(title:String,value:String,icon:ImageVector,c:Color) {
    Column(Modifier.weight(1f),horizontalAlignment=Alignment.CenterHorizontally) {
        Row(verticalAlignment=Alignment.CenterVertically) {
            Icon(icon,null,Modifier.size(16.dp),tint=c)
            Label(title,Modifier.padding(start=4.dp),muted,14)
        }
        Label(value,Modifier.padding(top=5.dp),size=19,bold=true)
    }
}
