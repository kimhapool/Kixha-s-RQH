# Sidewire 1.3.0

Windows 10/11에서 Node.js 24와 .NET Framework 4.x 내장 컴파일러를 사용한다. PowerShell로 소스 폴더의 `./build.ps1`을 실행하면 잠금 파일에 맞춰 의존성을 설치하고 상위 폴더의 `outputs`에 HTML과 Windows 실행기를 생성한다. 앱 실행 시 npm이나 개발 서버는 필요 없다.

- `app.js`는 WebRTC 연결 협의, WebView2 메시지 처리, 송수신과 검증을 처리한다. 일반 P2P에서만 [Cloudflare STUN](https://developers.cloudflare.com/realtime/turn/)을 사용한다.
- `Roster.cs`는 Radmin VPN의 활성 26.x IPv4 어댑터와 RvRvpnGui가 Windows 접근성 인터페이스에 노출하는 이름, 주소, 네트워크를 읽는다. 창 조작은 하지 않는다. 라드민 프로그램 구조나 표시 상태에 따라 일부 항목이 누락될 수 있다. 명단에 있는 주소 중 Sidewire 응답이 없는 주소만 해당 어댑터의 원본 IP로 ICMP 확인한다.
- `Radmin.cs`는 라드민 탭을 선택한 동안 UDP 43867로 브로드캐스트와 개별 검색을 수행한다. 소켓 수신 인터페이스와 발신 주소를 검사한다. 최근 14초 이내 응답만 목록에 남기고 주기적으로 다시 그린다. 네트워크별 필터는 접근 권한과 무관하다.
- TCP 43867에서 Windows SslStream과 TLS 1.2로 연결한다. 송신 측에서 탐색 응답의 인증서 지문과 서버 인증서를 대조한다. 신뢰할 수 있는 별도 채널로 양쪽의 일회성 확인 번호를 대조해야 한다. 자동으로 상대 신원을 보증하지 않는다. 라드민 내 경로 유형은 판별하지 않는다.
- `page.html`은 화면과 아이콘 원본이다. `build.mjs`가 스크립트와 @noble/hashes 라이선스를 하나의 HTML에 넣는다.
- `Launcher.cs`는 WebView2로 전용 Windows 창을 연다. 창과 알림 영역에서 DPI에 맞는 화살표 아이콘을 쓴다. `Icon.cs`는 16~256px에 맞춘 19개 프레임을 생성한다. [Microsoft의 크기별 지침](https://learn.microsoft.com/en-us/windows/apps/design/style/iconography/app-icon-construction)을 따랐다.
- 빌드 시 NuGet에서 [WebView2 SDK 1.0.4402.50](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.4402.50)을 내려받고 SHA-256을 검증한다. `--extract-only`는 창을 띄우지 않고 내장 HTML, 로더와 고지문을 추출한다. WebView2 초기화에 실패하면 기본 브라우저를 사용한다.
- Windows x64에서 빌드 후 `./check-native.ps1`로 내장 리소스와 앱의 두 창을 검증할 수 있다. `python package_release.py`는 배포용 및 소스 ZIP을 만든다.
- `qa.py`와 `check_pair.py`는 Python Playwright와 로컬 Edge, Chrome을 사용하는 개발용 테스트다. `python -X utf8 qa.py full`은 로컬에서 임시 HTTP 수신 페이지와 브라우저 전용 저장소를 사용해 파일 쓰기를 검사한다. 실제 파일을 주고받는 경로는 WebRTC다. `check_pair.py`는 `SW_EXTRACT` 환경 변수에 EXE에서 추출한 HTML 절대 경로를 지정하고 실행한다.

## 1.3.0 Windows 기능

1. Windows에서 PowerShell 7, Node.js와 .NET 10 SDK를 준비하고 소스 폴더에서 `./build.ps1`을 실행한다.
2. `./installer.ps1`은 로컬 .tools 폴더에 WiX 5.0.2를 설치하고 현재 사용자용 MSI를 만든다. 이후 `python package_release.py`로 ZIP을 묶는다. 빌드한 EXE를 MSI로 설치해야 업데이트 확인이 시작된다.
3. 공식 배포자는 앱과 매니페스트, 웹 화면, 사용법, 패키지 버전을 함께 올린 뒤 `./installer.ps1 -PublishFeed`를 실행한다. 이 명령은 빌드한 MSI에 대해 update.json을 생성한다. `./check-update.ps1`로 검증하고 MSI를 Sidewire.msi로 복사해 update.json과 같은 커밋에 배포한다. 배포 후 `./check-update.ps1 -Online`으로 공개 파일을 검증한다.
4. 공식 서명 키는 배포 PC의 Windows 사용자 CNG 키 저장소에 내보내기 금지로 생성한 Kixha.Sidewire.Update.v1이다. 소스에는 공개 키만 포함한다. 이 사용자 프로필을 잃으면 기존 설치판에 자동 업데이트를 배포할 수 없으므로 새 키의 MSI를 직접 재설치해야 한다. 별도 배포판은 자체 주소와 UpgradeCode, 키를 사용한다. 키 초기화는 별도 프로젝트에서만 SignFeed.exe --init으로 진행한다.
5. `./check-installer.ps1`은 별도 이름과 제품 ID를 사용해 테스트 앱을 설치하고 업그레이드한 뒤 제거한다. 업데이트 후 백그라운드 재시작 인수도 확인한다. 운영 앱에는 적용하지 않는다.

설치본은 GitHub의 고정된 HTTPS 경로에서 시작 12초 후와 4시간마다 서명된 버전 정보를 조회한다. 새 버전일 때만 MSI를 받고 버전과 SHA-256에 대한 RSA 서명 및 파일 해시를 검증한다. 연결 중이거나 요청, 미저장 전송, 다운로드, 대화상자가 있으면 대기한다. Windows Installer가 성공한 뒤 기존 창 또는 트레이 상태로 재시작한다. 설치 로그는 LocalAppData 아래 Sidewire/Updates/install.log에 남긴다. 업데이트 검증 서명은 Windows 게시자 인증서와 별개다.

- 1.2.0의 자동 수신 설정을 이어받는다. 활성화하면 라드민 모드에서 새 요청의 세션 ID에 대해 자동으로 수락을 전송한다. 연결 성공 후 상대 이름과 주소를 Windows 알림으로 알린다. 기존 연결과 보류 중인 요청은 설정을 바꿔도 그대로 유지한다. 일반 WebRTC의 초대 절차에는 영향이 없다.
- `check-native.ps1`은 숨긴 수신 창에서 수락 버튼 조작 없이 연결하고 받은 파일의 내용을 확인한다. 자동 수신을 끈 뒤 다음 요청을 수동으로 거절하는 경우도 검사한다.

- `Desktop.cs`가 현재 사용자의 시작프로그램 폴더에서 Sidewire.lnk를 관리한다. 첫 실행 시 등록하며 자동 실행을 해제하면 이후 실행해도 다시 등록하지 않는다. `--background`는 트레이에서 시작한다. 이미 실행 중인 앱은 사용자 세션의 이름 있는 이벤트로 창을 복원한다.
- `Launcher.cs`에서 창 닫기와 종료를 구별한다. Windows 알림은 NotifyIcon을 사용한다. 설정과 마지막 연결 방식은 LocalAppData의 Sidewire 폴더에 보관한다. 라드민을 선택했다면 어댑터가 늦게 준비돼도 재시도한다.
- 자동 저장은 연결한 상대가 보내는 파일에만 적용한다. 256 KiB씩 임시 파일에 기록한 뒤 SHA-256이 일치하면 Windows 영역 정보를 붙이고 이름 충돌을 피해 이동한다. 사용자가 직접 승인하는 기존 저장 방식도 유지한다.
- `check-native.ps1`은 테스트 폴더에만 시작 바로가기를 만들고 실제 알림 표시를 억제한다. 숨김 시작, 닫기 취소, 설정 변경, 알림 호출, 두 연결 방식의 자동 수신 및 기존 파일 보존을 검사한다. 실제 재로그인, 트레이 상호작용과 Windows 배너 표시는 별도 확인 대상이다.

## 연결 검증

- Windows x64와 .NET Framework 4.8에서 `./check-vpn.ps1`로 루프백 핑, 목록 병합, 만료, 자동 발견, TLS 연결을 시험한다. 실제 VPN 어댑터가 있으면 패킷을 보내지 않고 소켓 바인딩까지 검사한다. 선택 인자 `-ReadLocalList`는 열려 있는 Radmin 창에서 명단을 읽고 수만 출력한다.
- `python -X utf8 roster_ui.py`는 가상 명단으로 온라인 필터, 그룹 선택, 작은 화면과 재시도를 검사한다. 단일 HTML은 일반 P2P 전용이다.
- `./check-native.ps1`은 화면에 표시하지 않는 WebView2 인스턴스로 두 모드를 각각 연결해 2,097,385바이트 파일을 양방향 전송하고 저장본을 비교한다. 라드민 모드는 두 루프백 IP로 자동 발견, 거절 후 다시 연결, 12 MiB 파일 중단 후 이어받기와 독립 해시 검사를 통과했다. 실제 라드민 네트워크를 사이에 둔 두 PC 테스트는 남아 있다.

일반 P2P는 같은 Windows PC의 서로 다른 Edge와 Chrome 프로세스에서 검증했다. 양방향 동시 전송, 잘못된 코드, 수신 거절, 취소, 빈 파일, 한글 파일명, 연결 종료 뒤 다운로드, 잘못된 해시 거부를 확인했다. 144 MiB 전송 중 연결을 끊었다가 새 초대와 응답으로 재연결했다. 전송 전후 SHA-256이 일치했다. 브라우저의 [파일 쓰기 API](https://developer.chrome.com/docs/capabilities/web-apis/file-system-access)는 저장 대화상자 대신 브라우저 전용 임시 저장소의 파일 핸들을 넣어 시험했다.

1.0.1에서는 전용 Windows 창 두 개를 배경에서 열어 실제 창과 트레이 아이콘을 추출하고, 2,097,385바이트씩 양방향으로 전송 후 저장한 파일의 모든 바이트를 비교했다.

실제 다른 두 PC의 NAT 통과, 학교망, Android와 iOS 실기기, Windows 기본 저장 대화상자의 수동 선택, 10 GB 이상 전송은 검증 범위 밖이다. 앱을 다시 실행하면 이전 세션을 복원할 수 없다. 파일명과 주소를 공유하지 않고 양쪽 진단 기록으로 연결을 확인할 수 있다.
