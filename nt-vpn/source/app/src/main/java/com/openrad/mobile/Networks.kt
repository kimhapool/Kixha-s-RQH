package com.openrad.mobile

import androidx.compose.foundation.selection.toggleable
import androidx.compose.foundation.text.selection.SelectionContainer
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.ui.focus.FocusDirection
import androidx.compose.ui.draw.clip
import androidx.compose.animation.core.*
import androidx.compose.ui.window.DialogWindowProvider
import androidx.compose.material.icons.automirrored.rounded.Article
import androidx.compose.material.icons.automirrored.rounded.Logout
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

fun messageKo(text:String):String {
    val msg=text.lowercase()
    if("connection lost" in msg && "retrying" in msg) return "연결이 끊겨 다시 연결하고 있습니다."
    if("registration" in msg && ("unknown" in msg || "pending" in msg)) return "기기를 등록하지 못했습니다. 설정에서 기기 등록을 초기화한 뒤 다시 시도하세요."
    if("peer disconnected" in msg) return "상대 기기와 연결이 끊겼습니다."
    if("stream closed" in msg && !msg.startsWith("connection failed") && ": " in msg) return "상대 기기와 연결이 끊겼습니다."
    if("stream closed" in msg || "connection failed" in msg) return "서버 연결이 끊겼습니다. 다시 연결하세요."
    return when {
        "password" in msg || "join refused" in msg -> "네트워크 이름과 비밀번호를 확인하세요."
        "operation refused" in msg -> "서버가 요청을 거절했습니다. 네트워크 이름이나 권한을 확인하세요."
        "pending registration" in msg || "registration intent" in msg -> "기기 등록 결과를 확인할 수 없습니다. 설정에서 등록 상태를 확인하세요."
        "timeout" in msg || "timed out" in msg -> "응답 시간이 초과됐습니다. 다시 시도하세요."
        "connect failed" in msg || "unreachable" in msg || "connection refused" in msg -> "서버에 연결할 수 없습니다. 인터넷 연결을 확인하세요."
        text.isBlank() -> "연결에 실패했습니다. 다시 시도하세요."
        else -> text.take(200)
    }
}


@Composable
fun Preferences(modifier:Modifier,c:AppSettings,vm:OpenRadViewModel,active:Boolean,open:(String)->Unit,license:()->Unit) {
    Column(modifier.verticalScroll(rememberScrollState()).padding(top=6.dp,bottom=28.dp)) {
        PanelRow("기기 이름",c.nodeName,Icons.Rounded.PhoneAndroid,sea) {open("name")}
        Section("연결")
        Column(Modifier.clip(curve).background(card)) {
            Setting("앱 실행 시 자동 연결",Icons.Rounded.PowerSettingsNew,c.autoConnect){vm.saveSettings(c.copy(autoConnect=it))}
            Rule(58)
            Setting("연결이 끊기면 재시도",Icons.Rounded.Refresh,c.autoReconnect){vm.saveSettings(c.copy(autoReconnect=it))}
            Rule(58)
            Setting("릴레이만 사용",Icons.Rounded.Route,c.forceRelay){vm.saveSettings(c.copy(forceRelay=it))}
            Rule(58)
            Setting("LAN 검색 패킷 전송",Icons.Rounded.Sensors,c.outgoingBroadcasts){vm.saveSettings(c.copy(outgoingBroadcasts=it))}
        }
        Section("앱 정보")
        PanelRow("오픈소스 라이선스","NT-VPN  1.1.0",Icons.AutoMirrored.Rounded.Article,green,click=license)
        TextButton({open("reset")},Modifier.padding(top=16.dp).heightIn(min=48.dp),enabled=!active,
            colors=ButtonDefaults.textButtonColors(contentColor=colors.error)) {
            Icon(Icons.Rounded.RestartAlt,null,Modifier.size(20.dp))
            Text("기기 등록 초기화",Modifier.padding(start=6.dp))
        }
    }
}

@Composable
fun Setting(title:String,icon:ImageVector,value:Boolean,change:(Boolean)->Unit) {
    val rotation by animateFloatAsState(if(value) 0f else -30f, spring(stiffness=520f),label="설정 아이콘")
    val tint by animateColorAsState(if(value)accent else dim,label="설정 색상")
    Row(Modifier.fillMaxWidth().toggleable(value,role=Role.Switch,onValueChange=change).padding(horizontal=17.dp,vertical=16.dp),
        verticalAlignment=Alignment.CenterVertically) {
        Icon(icon,null,Modifier.size(23.dp).graphicsLayer {rotationZ=rotation*(1+rotation/30f)*3},tint=tint)
        Txt(title,Modifier.weight(1f).padding(start=14.dp,end=10.dp),sp=15,lines=4)
        PixelSwitch(value)
    }
}

@Composable
fun Credits(modifier:Modifier) {
    val context=LocalContext.current
    var font by rememberSaveable {mutableStateOf(false)}
    val license=remember(font){context.assets.open(if(font)"Galmuri-LICENSE.txt" else "OpenRad-LICENSE.txt").bufferedReader().use{it.readText()}}
    val uri=LocalUriHandler.current
    val url=if(font)"https://github.com/quiple/galmuri" else "https://github.com/gringoestrangeiro/openrad"
    var missing by remember { mutableStateOf(false) }
    Column(modifier.verticalScroll(rememberScrollState()).padding(bottom=32.dp)) {
        Row(Modifier.fillMaxWidth(),horizontalArrangement=Arrangement.spacedBy(12.dp)){
            FilterChip(!font,{font=false},{Text("OpenRad")})
            FilterChip(font,{font=true},{Text("갈무리")})
        }
        PanelRow(if(font)"Galmuri" else "OpenRad",if(font)"SIL Open Font License" else "MIT License",Icons.Rounded.Code,sea) {
            missing=runCatching{uri.openUri(url)}.isFailure
        }
        if(missing) Txt(url,Modifier.padding(12.dp),accent,14)
        SelectionContainer {
            Text(license,Modifier.padding(horizontal=6.dp,vertical=20.dp),color=dim,fontSize=15.sp,lineHeight=23.sp)
        }
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun Form(mode:String,device:String,close:()->Unit,submit:(String,CharArray)->Unit) {
    val rename=mode=="name"
    val create=mode=="create"
    val title=if(rename)"기기 이름" else if(create)"새 네트워크 만들기" else "네트워크 참가"
    var name by remember {mutableStateOf(if(rename) device else "")}
    var pw by remember {mutableStateOf("")}
    var confirm by remember {mutableStateOf("")}
    var reveal by remember {mutableStateOf(false)}
    var error by remember {mutableIntStateOf(0)}
    fun send() {
        error=when {
            !validateNetworkName(name) -> 1
            !rename && !validateNetworkPassword(pw) -> 2
            create && pw!=confirm -> 3
            else -> 0
        }
        if(error==0) {
            submit(name,pw.toCharArray())
            pw="";confirm=""
        }
    }
    val shake=remember{Animatable(0f)}
    LaunchedEffect(error){
        if(error!=0) shake.animateTo(0f,keyframes{
            durationMillis=265
            -6f at 44
            5f at 99
            -3f at 150
            2f at 195
        })
    }
    val sheet=rememberModalBottomSheetState(skipPartiallyExpanded=true)
    ModalBottomSheet(onDismissRequest=close,sheetState=sheet,containerColor=card,shape=CutCornerShape(topStart=14.dp,topEnd=14.dp),
        dragHandle=null) {
        val view=LocalView.current
        val night=isSystemInDarkTheme()
        SideEffect {
            (view.parent as? DialogWindowProvider)?.window?.let { win->
                val bars=androidx.core.view.WindowCompat.getInsetsController(win,view)
                bars.isAppearanceLightStatusBars=!night
                bars.isAppearanceLightNavigationBars=!night
            }
        }
        val fm=LocalFocusManager.current
        val next=KeyboardActions(onNext={fm.moveFocus(FocusDirection.Down)},onDone={fm.clearFocus();send()})
        Column(Modifier.fillMaxWidth().graphicsLayer {translationX=shake.value*1.dp.toPx()}.imePadding().verticalScroll(rememberScrollState())
            .padding(horizontal=22.dp).padding(top=12.dp,bottom=24.dp),verticalArrangement=Arrangement.spacedBy(12.dp)) {
            Box(Modifier.align(Alignment.CenterHorizontally).width(36.dp).height(4.dp).background(colors.outlineVariant,CircleShape))
            Row(verticalAlignment=Alignment.CenterVertically) {
                PixelIcon(if(rename)"phone" else if(create)"create" else "plug",26)
                Txt(title,Modifier.weight(1f).padding(start=11.dp),sp=20,bold=true)
                IconButton(close){Icon(Icons.Rounded.Close,"취소",tint=dim)}
            }
            val shape=CutCornerShape(5.dp)
            OutlinedTextField(name,{name=it;error=0},Modifier.fillMaxWidth(),singleLine=true,shape=shape,
                label={Text(if(rename)"이름" else "네트워크 이름")},isError=error==1,
                leadingIcon={ Icon(if(rename)Icons.Rounded.PhoneAndroid else Icons.Rounded.Lan,null) },
                keyboardOptions=KeyboardOptions(imeAction=if(rename) ImeAction.Done else ImeAction.Next),keyboardActions=next)
            if(!rename) {
                val visual=if(reveal) VisualTransformation.None else PasswordVisualTransformation()
                val keyboard=KeyboardOptions(keyboardType=KeyboardType.Password,imeAction=if(create) ImeAction.Next else ImeAction.Done)
                OutlinedTextField(pw,{pw=it;error=0},Modifier.fillMaxWidth(),singleLine=true,label={Text("비밀번호")},
                    shape=shape,isError=error==2,visualTransformation=visual,keyboardOptions=keyboard,keyboardActions=next,
                    leadingIcon={Icon(Icons.Rounded.Lock,null)},
                    trailingIcon={IconButton({reveal=!reveal}) {
                        Icon(if(reveal) Icons.Rounded.VisibilityOff else Icons.Rounded.Visibility,if(reveal)"숨기기" else "비밀번호 표시")
                    }})
                if(create) OutlinedTextField(confirm,{confirm=it;error=0},Modifier.fillMaxWidth(),singleLine=true,
                    label={Text("비밀번호 확인")},shape=shape,visualTransformation=visual,isError=error==3,
                    leadingIcon={Icon(Icons.Rounded.Lock,null)},keyboardActions=next,
                    keyboardOptions=keyboard.copy(imeAction=ImeAction.Done))
            }
            if(error!=0) Txt(when(error){1->"이름을 1~255자로 입력하세요.";2->"비밀번호를 6~256자로 입력하세요.";else->"비밀번호가 서로 다릅니다."},
                Modifier.semantics{ liveRegion=LiveRegionMode.Polite },colors.error,14,lines=4)
            Button(::send,Modifier.padding(top=6.dp).fillMaxWidth().heightIn(min=56.dp),shape=shape,border=BorderStroke(2.dp,keyInk)) {
                Text(if(rename)"저장" else if(create)"만들기" else "참가하기",fontSize=17.sp,fontWeight=FontWeight.Bold)
            }
        }
    }
}

@Composable
fun Catalog(modifier:Modifier,vm:OpenRadViewModel,sending:Boolean,join:(String)->Unit) {
    val query by vm.discoverQuery.collectAsStateWithLifecycle()
    val found by vm.publicResults.collectAsStateWithLifecycle()
    val loading by vm.publicBusy.collectAsStateWithLifecycle()
    val more by vm.publicHasMore.collectAsStateWithLifecycle()
    val focus=LocalFocusManager.current
    val list=rememberLazyListState()
    LaunchedEffect(query){list.scrollToItem(0)}
    Column(modifier) {
        TextField(query,{vm.discoverQuery.value=it.take(255)},Modifier.fillMaxWidth().padding(top=6.dp,bottom=16.dp),
            leadingIcon={if(loading) Scanning(accent) else Icon(Icons.Rounded.Search,null)},placeholder={Text("네트워크 검색")},shape=CutCornerShape(8.dp),singleLine=true,
            keyboardOptions=KeyboardOptions(imeAction=ImeAction.Search),keyboardActions=KeyboardActions(onSearch={focus.clearFocus()}),
            colors=TextFieldDefaults.colors(focusedContainerColor=card,unfocusedContainerColor=card,
                focusedIndicatorColor=Color.Transparent,unfocusedIndicatorColor=Color.Transparent),
            trailingIcon={if(query.isNotEmpty()) IconButton({vm.discoverQuery.value=""}) { Icon(Icons.Rounded.Close,"검색어 지우기") }})
        if(loading) LinearProgressIndicator(Modifier.fillMaxWidth())
        if(found.isEmpty()&&!loading) Empty("검색 결과 없음",Icons.Rounded.SearchOff)
        LazyColumn(Modifier.clip(curve),state=list,contentPadding=PaddingValues(bottom=22.dp)) {
            itemsIndexed(found) { i,net ->
                val shape=CutCornerShape(if(i==0)8.dp else 0.dp,if(i==0)8.dp else 0.dp,
                    if(i==found.lastIndex)8.dp else 0.dp,if(i==found.lastIndex)8.dp else 0.dp)
                Column(Modifier.background(card,shape)){
                    Row(Modifier.fillMaxWidth().padding(14.dp),verticalAlignment=Alignment.CenterVertically) {
                        PixelIcon("world",29)
                        Column(Modifier.weight(1f).padding(horizontal=10.dp)) {
                            Txt(net.name,sp=15,bold=true)
                            Txt(net.reportedCount.toString()+"명",Modifier.padding(top=3.dp),dim,13)
                        }
                        FilledTonalButton(shape=CutCornerShape(5.dp),onClick={join(net.name)},enabled=!net.joined&&!sending,
                            colors=ButtonDefaults.filledTonalButtonColors(containerColor=colors.primaryContainer,contentColor=colors.onPrimaryContainer),
                            contentPadding=PaddingValues(horizontal=16.dp)) {
                            Text(if(net.joined)"참가 중" else "참가",fontWeight=FontWeight.Bold)
                        }
                    }
                    if(i<found.lastIndex) Rule(62)
                }
            }
            if(more) item { TextButton({vm.loadMorePublic()},Modifier.fillMaxWidth(),enabled=!loading){Text("더 보기")} }
        }
    }
}

@Composable
fun Empty(title:String,ic:ImageVector) {
    Column(Modifier.fillMaxWidth().padding(vertical=32.dp),horizontalAlignment=Alignment.CenterHorizontally) {
        Badge(ic,dim,60)
        Txt(title,Modifier.padding(top=12.dp),dim,15)
    }
}

@Composable
fun Peers(modifier:Modifier,n:NetworkInfo,s:Snapshot,vm:OpenRadViewModel,copy:(String)->Unit,open:(String)->Unit) {
    var ping by remember {mutableIntStateOf(0)}
    val peers=s.peers.filter { n.networkId in it.networkIds }.sortedBy { it.state!=PeerState.CONNECTED }
    val admin=n.ownRole==MemberRole.ADMIN
    LazyColumn(modifier,contentPadding=PaddingValues(bottom=26.dp)) {
        item {
            Box(Modifier.fillMaxWidth().aspectRatio(1.8f).clip(curve)) {
                SignalLandscape(Modifier.matchParentSize(),peers.any{it.state==PeerState.CONNECTED},peers.any{it.state==PeerState.CONNECTING},ping,peers.count{it.state==PeerState.CONNECTED})
            }
            val role=if(n.pendingApproval)"관리자 승인 대기 중" else if(admin)"관리자" else "멤버"
            Txt("내 기기 · "+role,Modifier.padding(vertical=12.dp),dim,14,true)
            PanelRow(s.nodeName ?: "내 기기",s.vip.orEmpty(),Icons.Rounded.PhoneAndroid,sea,true) {s.vip?.let(copy)}
            Row(Modifier.fillMaxWidth().padding(top=18.dp,bottom=8.dp),verticalAlignment=Alignment.CenterVertically) {
                Txt("다른 기기 "+peers.size+"대",Modifier.weight(1f),sp=18,bold=true)
                TextButton({vm.retryPeers()},enabled=peers.isNotEmpty()) {
                    Icon(Icons.Rounded.Refresh,null,Modifier.size(18.dp))
                    Text("다시 연결",Modifier.padding(start=5.dp))
                }
            }
            if(peers.isEmpty()) Empty("다른 기기 없음",Icons.Rounded.DevicesOther)
        }
        items(peers,key={it.rid}) { p ->
            val connected=p.state==PeerState.CONNECTED
            val state=when(p.state) {
                PeerState.CONNECTED -> when(p.transport) {Transport.DIRECT_UDP->"UDP";Transport.DIRECT_TCP->"TCP";Transport.RELAY->"릴레이";else->"연결됨"}
                PeerState.CONNECTING,PeerState.ONLINE_QUEUED -> "연결 중"
                PeerState.OFFLINE -> "오프라인"
                PeerState.REFUSED -> "거절됨"
                else -> "연결 실패"
            }
            Row(Modifier.fillMaxWidth().padding(bottom=8.dp).clip(curve).background(card).padding(horizontal=14.dp,vertical=12.dp),
                verticalAlignment=Alignment.CenterVertically) {
                Column(Modifier.weight(1f).clickable(onClickLabel="주소 복사"){copy(p.vip)}.padding(vertical=4.dp)) {
                    Row(verticalAlignment=Alignment.CenterVertically) {
                        Box(Modifier.size(9.dp).background(if(connected)green else dim,CircleShape))
                        Txt(p.name.ifBlank{p.vip},Modifier.padding(start=8.dp),bold=true)
                    }
                    Row(Modifier.padding(top=5.dp),verticalAlignment=Alignment.CenterVertically) {
                        Txt(p.vip+"  ·  "+state,Modifier.weight(1f,false),if(connected)green else dim,14)
                        Icon(Icons.Rounded.ContentCopy,null,Modifier.padding(start=6.dp).size(15.dp),tint=dim)
                    }
                }
                if(connected) FilledTonalButton({ping++;vm.testRtt(p.rid)},shape=CutCornerShape(5.dp),enabled=!p.rttRunning,modifier=Modifier.padding(start=8.dp),
                    contentPadding=PaddingValues(horizontal=14.dp)) {
                    Text(when {p.rttRunning->"측정 중";p.rttFailed->"응답 없음";p.rttMs!=null->p.rttMs.roundToInt().toString()+" ms";else->"핑 측정"})
                }
            }
        }
        item {
            TextButton({open(if(admin)"delete" else "leave")},Modifier.padding(top=20.dp)) {
                Icon(if(admin)Icons.Rounded.DeleteOutline else Icons.AutoMirrored.Rounded.Logout,null,Modifier.size(19.dp),tint=colors.error)
                Text(if(admin)"네트워크 삭제" else "네트워크 나가기",Modifier.padding(start=6.dp),color=colors.error)
            }
        }
    }
}
