# Sunken NAS 1.7.0 빌드

Windows 10 또는 11 x64에서 Rust stable MSVC, Visual Studio C++ Build Tools와 Windows SDK, Node.js 22 이상, PowerShell 7을 준비합니다. MSI 빌드는 .NET SDK와 WiX 5.0.2를 사용합니다. 실행 환경에는 WebView2 Runtime이 필요합니다.

소스 폴더에서 실행합니다.

```powershell
./build.ps1 -Msi
```

`../outputs` 안에 `Sidewire.exe`와 `Sidewire-1.7.0.msi`가 생성됩니다. 사용자별 설치이며 기존 UpgradeCode를 유지합니다. 설치 서비스를 실행하는 별도 서버는 없습니다.

## 코드 구성

- `src/main.rs`는 tao와 wry로 Windows 창과 내장 HTML을 연결합니다. `src/desktop.rs`는 트레이, 알림, 시작 프로그램과 설정을 관리합니다.
- `src/roster.rs`와 `src/vpn.rs`는 활성 26.x 인터페이스를 사용합니다. Windows 접근성 API로 RvRvpnGui의 네트워크 목록을 읽고 멤버별 응답을 확인합니다. 응답이 14초 이상 없으면 다음 갱신에서 제외합니다.
- `src/channel.rs`는 기본 SW-RV1 TLS 연결에 제어 메시지와 파일 순서를 기록합니다. 단일 연결은 32 KiB 프레임으로 전송합니다. 검색 응답의 인증서 지문을 확인하고 양쪽 확인 번호를 표시합니다. 최초 검색만으로 상대를 신뢰할 수 없으므로 별도 채널에서 번호를 대조합니다.
- `src/lanes.rs`는 1.7.0 양쪽에서 같은 포트에 SW-RV2 TLS 연결을 최대 6개 추가합니다. 승인한 상대의 IP, 서버 인증서와 세션별 토큰을 확인합니다. 16~256 KiB 블록을 쓸 수 있는 연결에 분배하고 정해진 순서로 수신합니다. 각 큐와 해시 기록은 크기를 제한합니다.
- `src/source.rs`는 라드민 파일 선택과 원본 읽기, `src/disk.rs`는 수신 파일 크기 및 해시 검증과 이름 충돌 방지, Windows 영역 정보 기록을 담당합니다. 파일 선택과 Windows에서 끌어놓기 모두 원본 경로를 화면에 전달하지 않고 Rust에서 파일을 엽니다.
- `app.js`는 라드민 멤버 목록과 양방향 전송 상태를 처리합니다. `page.html`, `pulse.css`, `pulse.js`는 화면과 실제 처리량 표시를 담당합니다. `build.mjs`가 글꼴과 코드를 묶어 WebView2에 내장합니다.
- `src/update.rs`는 정해진 GitHub 경로의 MSI와 포터블 EXE의 개별 업데이트 서명과 파일 해시를 검증합니다. 서명 도구 `SignFeed.cs`는 배포자 전용입니다. 일반 빌드에는 개인 키가 필요 없습니다. 기존 CNG 키를 가진 배포자만 `./installer.ps1 -PublishFeed`를 사용합니다. 개인 키를 소스에 추가하지 마세요.
- `Icon.cs`는 미리 포함된 ICO와 PNG의 생성 도구입니다. `InstallerProbe.cs`는 설치 시험 도구입니다. 앱 프로세스는 Rust로 빌드합니다.

- `src/codec.rs`는 피어끼리 지원 여부를 확인한 뒤 독립된 LZ4 블록만 사용합니다. 압축 전후 크기와 복원 크기를 제한하며 마지막 파일은 원본 SHA-256으로 검사합니다. `app.js`는 수신 확인 속도로 송신 대기량과 병렬 블록 크기를 조절합니다. 수신 스레드는 다음 헤더가 없어도 35ms 후 누적 진행량을 전달합니다.

## 확인 방법

```powershell
python -m pip install playwright cryptography
./build.ps1 -Test -Msi
./check-installer.ps1
python -X utf8 tests/upgrade.py
python -X utf8 tests/views.py
cargo test --release --features qa compatibility::adapter -- --ignored --nocapture
python -X utf8 package_release.py
```

Edge를 설치한 Windows PC에서 시험합니다. `-Test`는 기능 테스트용 Rust 실행 파일 두 개를 숨김 창으로 띄웁니다. 라드민 테스트 주소는 루프백이고 포트는 44871입니다. 실제 사용자의 설정, 트레이와 라드민 멤버는 사용하지 않습니다. `tests/views.py`의 이름과 주소는 예시입니다. `check-installer.ps1`은 별도 제품 ID로 두 버전을 설치하고 재시작 인수와 제거를 검사합니다.

`tests/upgrade.py`는 임시 폴더에서 1.6.0 버전 번호를 붙인 새 업데이트 코드를 빌드하고 일회용 테스트 키와 로컬 피드를 사용합니다. 실제 배포 키는 필요 없습니다. 설정이 열린 상태에서 자동 확인, 별도 제품 ID의 MSI 업그레이드, 이름을 바꾼 포터블 EXE 교체와 트레이 재시작을 확인합니다. `tests/native.py rate`는 중간에 연결을 끊지 않고 루프백 TLS 전송을 측정한 뒤 같은 파일명으로 양방향 동시 전송과 내용 검증을 실행합니다.

`-Test`에는 96.10 MiB 전송 중 검증 정보와 완료 응답의 첫 전송을 생략하는 `loss`, 마지막 메시지만 생략하는 `sealonly`, 0바이트 파일, 단일 연결 대체 시험이 포함됩니다. 아래 추가 시험은 QA 빌드에서만 실행합니다.

```powershell
$env:CARGO_TARGET_DIR = [IO.Path]::GetFullPath("$PWD\..\target")
cargo build --locked --release --features qa
python -X utf8 tests/native.py limit single delay
python -X utf8 tests/native.py limit delay
python -X utf8 tests/native.py shared
python -X utf8 tests/native.py shared rate
python -X utf8 tests/native.py mixed
python -X utf8 tests/native.py thin
python -X utf8 tests/native.py stall
python -X utf8 tests/native.py big
python -X utf8 tests/screens.py
```

`limit`은 TCP 연결별로 초당 5,000,000바이트에 해당하는 전송 대기 시간을 적용합니다. `delay`는 진행 확인 처리를 180ms 늦춥니다. `shared`는 방향별로 모든 연결을 합해 초당 1,000,000바이트, `thin`은 120,000바이트로 제한하고 진행 확인을 180ms 지연합니다. `mixed`는 1 MiB 단위로 반복 행과 난수를 번갈아 보냅니다. `stall`은 1 MiB에서 3초간 멈춥니다. 실제 회선의 손실과 VPN 오버헤드는 반영하지 않습니다. `rate`를 함께 쓰면 양방향 동시 전송과 동명 파일 검증도 실행합니다. `screens.py`는 실제 내장 화면에 가상 멤버와 테스트 메시지를 전달합니다. `big`은 2,500,000,000바이트 원본과 수신본 때문에 여유 공간 6GB 이상이 필요합니다.

배포 시 `./build.ps1 -PublishFeed`가 생성한 `update.json`과 `portable.json`을 각각 `Sidewire.msi`, `Sidewire.exe`와 함께 게시하고 `cargo test --locked --release update::tests::live -- --ignored`로 두 파일을 검증합니다.

`src/compatibility.rs`의 previous 시험은 1.3.0의 SW-RV1 테스트 상대가 별도로 실행 중일 때만 사용합니다. `CLIENT` 환경 변수가 있으면 Rust가 연결을 요청합니다. 이 시험은 127.0.0.3의 상대가 hello 메시지를 교환하는 구성입니다.

`notices.py`는 패키지 목록과 고지를 갱신합니다. 소스와 Windows ZIP은 `package_release.py`가 생성합니다. QA 실행 파일은 배포하지 않습니다.

