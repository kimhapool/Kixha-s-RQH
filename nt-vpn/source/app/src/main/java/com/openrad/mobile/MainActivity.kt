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
        denied=false
        val prefs = getSharedPreferences("permissions", MODE_PRIVATE)
        if (Build.VERSION.SDK_INT >= 33 && !prefs.getBoolean("asked", false) &&
            checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS) != android.content.pm.PackageManager.PERMISSION_GRANTED) {
            prefs.edit().putBoolean("asked", true).apply()
            notifications.launch(Manifest.permission.POST_NOTIFICATIONS)
        } else prepareVpn()
    }
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContent {
            vm = viewModel(factory = OpenRadViewModel.factory(application))
            LaunchedEffect(Unit) {
                if (savedInstanceState == null && vm.settings.value.autoConnect && vm.status.value.phase == ConnectionPhase.IDLE &&
                    VpnService.prepare(this@MainActivity) == null) vm.connect()
            }
            val night = isSystemInDarkTheme()
            SideEffect {
                val insets = androidx.core.view.WindowCompat.getInsetsController(window, window.decorView)
                insets.isAppearanceLightStatusBars = !night
                insets.isAppearanceLightNavigationBars = !night
                if (Build.VERSION.SDK_INT >= 29) window.isNavigationBarContrastEnforced = false
            }
            PhoneTheme { Dashboard(vm, denied, ::request) }
        }
    }
}

@Composable
fun Dashboard(vm: OpenRadViewModel, denied:Boolean, request:()->Unit) {
    val s by vm.snapshot.collectAsStateWithLifecycle()
    val st by vm.status.collectAsStateWithLifecycle()
    val cfg by vm.settings.collectAsStateWithLifecycle()
    val events by vm.activity.collectAsStateWithLifecycle()
    val session = st.phase == ConnectionPhase.CONNECTED
    val online = session && s.interfaceReady && s.vip != null
    val active = session || st.phase in listOf(ConnectionPhase.PROVISIONING,ConnectionPhase.CONNECTING)
    var page by rememberSaveable { mutableStateOf("home") }
    var dialog by rememberSaveable { mutableStateOf("") }
    var selected by rememberSaveable { mutableStateOf("") }
    var queued by rememberSaveable { mutableStateOf("") }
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
    fun command(action:String) {
        if(action=="public") page="public" else dialog=action
    }
    LaunchedEffect(online,denied,st.phase) {
        if (denied || st.phase==ConnectionPhase.ERROR) queued=""
        else if(online && queued.isNotBlank()) { command(queued); queued="" }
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
    val issue = when {
        denied -> "VPN 권한이 필요합니다. 다시 연결해 주세요."
        st.phase==ConnectionPhase.ERROR -> messageKo(st.message)
        session -> s.interfaceError
        else -> null
    }
    Scaffold(modifier=Modifier.background(colors.background),snackbarHost={ SnackbarHost(snack) },contentWindowInsets=WindowInsets.safeDrawing) { padding ->
        Box(Modifier.fillMaxSize().background(if(page=="home")skyTop else colors.background)
            .padding(top=padding.calculateTopPadding()).background(colors.background).padding(bottom=padding.calculateBottomPadding()).consumeWindowInsets(padding).imePadding(),contentAlignment=Alignment.TopCenter) {
            Column(Modifier.widthIn(max=640.dp).fillMaxSize().padding(horizontal=if(page=="home")0.dp else 18.dp)) {
                if(page!="home") TitleBar(page,network?.name.orEmpty(),::back)
                if(busy) LinearProgressIndicator(Modifier.fillMaxWidth())
                PageIn(Modifier.fillMaxWidth().weight(1f),page) {
                val area=Modifier.fillMaxSize()
                when(page) {
                    "home" -> Home(area,s,st,cfg,online,active,busy,issue,
                        toggle={
                            queued=""
                            if(active) vm.disconnect() else request()
                        },copy=::copy,retry={vm.retryInterface()},
                        command={ action ->
                            if(online) command(action)
                            else { queued=action; request() }
                        },select={selected=it;page="peers"},settings={page="settings"})
                    "public" -> Catalog(area,vm,busy) { submit(vm.joinPublic(it)) }
                    "peers" -> network?.let { Peers(area,it,s,vm,::copy) { dialog=it } }
                    "settings" -> Preferences(area,cfg,vm,active,{dialog=it},{page="credits"})
                    "credits" -> Credits(area)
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
            AlertDialog(icon={Icon(if(del) Icons.Rounded.DeleteOutline else Icons.Rounded.WarningAmber,null,tint=colors.error)},onDismissRequest={dialog=""},title={Text(if(reset)"기기 등록 초기화" else if(del)"네트워크 삭제" else "네트워크 나가기")},
                text={Text(when {reset->"현재 VPN 주소와 참가 기록을 복구할 수 없습니다. 초기화할까요?"
                    del->network?.name.orEmpty()+" 네트워크를 모든 멤버에게서 삭제할까요?"
                    else->network?.name.orEmpty()+"에서 나갈까요?"})},
                confirmButton={TextButton(onClick={
                    if(reset) {if(!active) submit(vm.resetIdentity())}
                    else network?.let {submit(if(del) vm.deleteNetwork(it.networkId) else vm.leaveNetwork(it.networkId))}
                    dialog=""
                }) {Text(if(reset)"초기화" else if(del)"삭제" else "나가기",color=colors.error)}},
                dismissButton={TextButton({dialog=""}){Text("취소")}})
        }
    }
}
