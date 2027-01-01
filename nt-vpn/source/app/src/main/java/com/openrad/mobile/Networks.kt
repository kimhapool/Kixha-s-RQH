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

fun messageKo(text:String):String {
    val msg=text.lowercase()
    if("connection lost" in msg && "retrying" in msg) return "연결이 끊겨 다시 연결하고 있습니다."
    if("registration" in msg && ("unknown" in msg || "pending" in msg)) return "기기를 등록하지 못했습니다. 설정에서 기기 등록을 초기화한 뒤 다시 시도하세요."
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
fun ListEntry(title:String,detail:String,icon:ImageVector,copyAction:Boolean=false,click:()->Unit) {
    Surface(onClick=click,shape=radius,color=panel,modifier=Modifier.fillMaxWidth().padding(bottom=8.dp)) {
        Row(Modifier.padding(horizontal=16.dp,vertical=16.dp),verticalAlignment=Alignment.CenterVertically) {
            Icon(icon,null,tint=blue)
            Column(Modifier.weight(1f).padding(horizontal=14.dp)) {
                Label(title,bold=true)
                if(detail.isNotEmpty()) Label(detail,Modifier.padding(top=3.dp),muted,14)
            }
            Icon(if(copyAction) Icons.Rounded.ContentCopy else Icons.Rounded.ChevronRight,if(copyAction)"주소 복사" else null,tint=muted)
        }
    }
}

@Composable
fun Preferences(modifier:Modifier,c:AppSettings,vm:OpenRadViewModel,active:Boolean,open:(String)->Unit,license:()->Unit) {
    Column(modifier.verticalScroll(rememberScrollState()).padding(bottom=26.dp)) {
        Spacer(Modifier.height(10.dp))
        ListEntry("기기 이름",c.nodeName,Icons.Rounded.PhoneAndroid) {open("name")}
        Label("연결",Modifier.padding(top=22.dp,bottom=12.dp),blue,15,true)
        Column(Modifier.background(panel,radius)) {
            Toggle("앱 실행 시 자동 연결",c.autoConnect){vm.saveSettings(c.copy(autoConnect=it))}
            Toggle("연결이 끊기면 재시도",c.autoReconnect){vm.saveSettings(c.copy(autoReconnect=it))}
            Toggle("릴레이만 사용",c.forceRelay){vm.saveSettings(c.copy(forceRelay=it))}
            Toggle("LAN 검색 패킷 전송",c.outgoingBroadcasts){vm.saveSettings(c.copy(outgoingBroadcasts=it))}
        }
        Label("앱 정보",Modifier.padding(top=28.dp,bottom=12.dp),blue,15,true)
        ListEntry("오픈소스 라이선스","NT-VPN  1.0.0",Icons.Rounded.Description,click=license)
        TextButton({open("reset")},enabled=!active,colors=ButtonDefaults.textButtonColors(contentColor=warning)) {
            Text("기기 등록 초기화")
        }
    }
}

@Composable
fun Toggle(title:String,value:Boolean,change:(Boolean)->Unit) {
    Row(Modifier.fillMaxWidth().clickable(role=Role.Switch) {change(!value)}
        .semantics {stateDescription=if(value) "켜짐" else "꺼짐"}.padding(horizontal=18.dp,vertical=14.dp),
        verticalAlignment=Alignment.CenterVertically) {
        Label(title,Modifier.weight(1f).padding(end=10.dp))
        Switch(value,null)
    }
}

@Composable
fun Form(mode:String,device:String,close:()->Unit,submit:(String,CharArray)->Unit) {
    val rename=mode=="name"
    val create=mode=="create"
    val title=if(rename)"기기 이름" else if(create)"네트워크 만들기" else "네트워크 참가"
    var name by remember {mutableStateOf(if(rename) device else "")}
    var pw by remember {mutableStateOf("")}
    var confirm by remember {mutableStateOf("")}
    var reveal by remember {mutableStateOf(false)}
    var error by remember {mutableStateOf("")}
    AlertDialog(onDismissRequest=close,title={Label(title,size=21,bold=true)},text={
        Column(Modifier.verticalScroll(rememberScrollState()),verticalArrangement=Arrangement.spacedBy(12.dp)) {
            OutlinedTextField(name,{name=it;error=""},Modifier.fillMaxWidth(),singleLine=true,
                label={Text(if(rename)"이름" else "네트워크 이름")})
            if(!rename) {
                val visual=if(reveal) VisualTransformation.None else PasswordVisualTransformation()
                val keyboard=KeyboardOptions(keyboardType=KeyboardType.Password)
                OutlinedTextField(pw,{pw=it;error=""},Modifier.fillMaxWidth(),singleLine=true,label={Text("비밀번호")},
                    visualTransformation=visual,keyboardOptions=keyboard,
                    trailingIcon={IconButton({reveal=!reveal}) {
                        Icon(if(reveal) Icons.Rounded.VisibilityOff else Icons.Rounded.Visibility,if(reveal)"숨기기" else "비밀번호 표시")
                    }})
                if(create) OutlinedTextField(confirm,{confirm=it;error=""},Modifier.fillMaxWidth(),singleLine=true,
                    label={Text("비밀번호 확인")},visualTransformation=visual,keyboardOptions=keyboard)
            }
            if(error.isNotEmpty()) Label(error,Modifier.semantics{ liveRegion=LiveRegionMode.Polite },warning,14,lines=4)
        }
    },dismissButton={TextButton(close){Text("취소")}},confirmButton={Button({
        error=when {
            !validateNetworkName(name) -> "이름을 1~255자로 입력하세요."
            !rename && !validateNetworkPassword(pw) -> "비밀번호를 6~256자로 입력하세요."
            create && pw!=confirm -> "비밀번호가 서로 다릅니다."
            else -> ""
        }
        if(error.isEmpty()) {
            submit(name,pw.toCharArray())
            pw="";confirm=""
        }
    }) {Text(if(rename)"저장" else if(create)"만들기" else "참가")}})
}

@Composable
fun Catalog(modifier:Modifier,vm:OpenRadViewModel,sending:Boolean,join:(String)->Unit) {
    val query by vm.discoverQuery.collectAsStateWithLifecycle()
    val found by vm.publicResults.collectAsStateWithLifecycle()
    val loading by vm.publicBusy.collectAsStateWithLifecycle()
    val more by vm.publicHasMore.collectAsStateWithLifecycle()
    Column(modifier) {
        OutlinedTextField(query,{vm.discoverQuery.value=it.take(255)},Modifier.fillMaxWidth().padding(vertical=10.dp),
            leadingIcon={Icon(Icons.Rounded.Search,null)},label={Text("네트워크 검색")},shape=radius,singleLine=true,
            trailingIcon={if(query.isNotEmpty()) IconButton({vm.discoverQuery.value=""}) { Icon(Icons.Rounded.Close,"검색어 지우기") }})
        if(loading) LinearProgressIndicator(Modifier.fillMaxWidth())
        if(found.isEmpty()&&!loading) Label("검색 결과 없음",Modifier.padding(vertical=28.dp),muted)
        LazyColumn(contentPadding=PaddingValues(bottom=22.dp)) {
            items(found) { net ->
                Row(Modifier.fillMaxWidth().padding(vertical=10.dp),verticalAlignment=Alignment.CenterVertically) {
                    Column(Modifier.weight(1f).padding(end=10.dp)) {
                        Label(net.name,bold=true)
                        Label(net.reportedCount.toString()+"명",color=muted,size=14)
                    }
                    FilledTonalButton(onClick={join(net.name)},enabled=!net.joined&&!sending) {
                        Text(if(net.joined)"참가 중" else "참가")
                    }
                }
                HorizontalDivider(color=edge)
            }
            if(more) item { TextButton({vm.loadMorePublic()},Modifier.fillMaxWidth(),enabled=!loading){Text("더 보기")} }
        }
    }
}

@Composable
fun Peers(modifier:Modifier,n:NetworkInfo,s:Snapshot,vm:OpenRadViewModel,copy:(String)->Unit,open:(String)->Unit) {
    val peers=s.peers.filter { n.networkId in it.networkIds }.sortedBy { it.state!=PeerState.CONNECTED }
    LazyColumn(modifier,contentPadding=PaddingValues(bottom=26.dp)) {
        item {
            Label(if(n.pendingApproval)"관리자 승인 대기 중" else if(n.ownRole==MemberRole.ADMIN)"관리자" else "멤버",
                Modifier.padding(vertical=10.dp),blue,14,true)
            ListEntry(s.nodeName ?: "내 기기",s.vip.orEmpty(),Icons.Rounded.PhoneAndroid,true) {s.vip?.let(copy)}
            Row(Modifier.fillMaxWidth().padding(top=18.dp),verticalAlignment=Alignment.CenterVertically) {
                Label("다른 기기 "+peers.size+"대",Modifier.weight(1f),size=18,bold=true)
                TextButton({vm.retryPeers()},enabled=peers.isNotEmpty()) {Text("다시 연결")}
            }
            if(peers.isEmpty()) Label("다른 기기 없음",Modifier.padding(vertical=24.dp),muted,15)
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
            Row(Modifier.fillMaxWidth().padding(vertical=8.dp),verticalAlignment=Alignment.CenterVertically) {
                Column(Modifier.weight(1f).clickable(onClickLabel="주소 복사"){copy(p.vip)}.padding(top=10.dp,bottom=10.dp,end=8.dp)) {
                    Label(p.name.ifBlank {p.vip},bold=true)
                    Label(p.vip+"  ·  "+state,Modifier.padding(top=5.dp),if(connected)mint else muted,14)
                }
                if(connected) OutlinedButton({vm.testRtt(p.rid)},enabled=!p.rttRunning) {
                    Text(when {p.rttRunning->"측정 중";p.rttFailed->"응답 없음";p.rttMs!=null->p.rttMs.roundToInt().toString()+" ms";else->"핑 측정"})
                }
            }
            HorizontalDivider(color=edge)
        }
        item {
            val admin=n.ownRole==MemberRole.ADMIN
            TextButton({open(if(admin)"delete" else "leave")},Modifier.padding(top=28.dp)) {
                Text(if(admin)"네트워크 삭제" else "네트워크 나가기",color=warning)
            }
        }
    }
}
