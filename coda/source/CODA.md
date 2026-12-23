# CODA 0.6.1 · Windows x64

CODA is an independent Rust desktop client for YouTube Music. It is a modified version of [Aeri / ytm-rs](https://github.com/grapedjuice/ytm-rs/tree/6e67f0aea9128295ff818fbf3ec492e43b587427) by grapedjuice and contributors. It has no affiliation with YouTube or Google.

## 0.6.1

기본 CODA 아이콘을 투명한 리본 모양으로 변경했습니다. 16~256픽셀 사이의 20개 크기를 포함하고, 20픽셀 이하와 40픽셀 이하에는 별도 도형을 사용합니다. 기존에 선택한 다른 아이콘은 유지됩니다.

## 시작하기

Windows 10 또는 11 x64에서 설치 프로그램을 실행하거나 CODA-Windows.zip을 쓰기 가능한 폴더에 풀고 CODA.exe를 실행하세요. 설치판은 사용자별로 설치되며 포터블판은 실행 파일 옆 data 폴더에 설정과 캐시를 보관합니다. 포터블판의 portable.txt 파일을 유지하세요. 두 파일 모두 코드 서명이 없습니다.

검색에서 곡을 선택하면 재생 화면이 열립니다. 가운데 앨범은 재생 또는 일시정지, 양옆 앨범은 해당 곡으로 이동합니다. 이전 곡이 없으면 대기열의 다른 곡을 미리 볼 수 있습니다. 대기열도 추천도 비어 있으면 없는 곡의 표지는 표시하지 않습니다.

- 파형을 클릭하거나 드래그해 재생 위치를 바꿉니다. 전체 오디오가 메모리에 들어오면 15분 이하 곡은 실제 음량을 분석합니다. 그전에는 재생 중인 오디오의 실시간 분석을 표시합니다.
- 상단 해 또는 달을 눌러 Day와 Night를 전환합니다. 작은 창은 하단에서 대기열과 재생 화면을 전환합니다.
- 대기열 더보기에서 순서 편집, 관련 콘텐츠, 댓글과 확장 플레이어를 열 수 있습니다. 확장 플레이어에서 영상, 세부 가사 도구와 기존 테마별 레이아웃을 쓸 수 있습니다. 재생 바의 더보기에서도 확장 플레이어로 이동할 수 있습니다.
- Ctrl+K로 명령을 검색하고 Ctrl+M으로 미니 플레이어를 전환합니다.
- 계정에 저장되는 좋아요, 보관함, 업로드, 구독 등은 로그인과 계정 권한이 필요합니다. 공개 검색이 곡 목록을 주지 않을 때는 검색된 앨범 최대 3개에서 일치하는 곡을 찾습니다. 지역이나 서비스 상태에 따라 일부 결과가 없을 수 있습니다.
- Discord 상태 표시는 기본적으로 꺼져 있습니다. Last.fm을 사용할 때에는 본인 애플리케이션의 CODA_LASTFM_API_KEY와 CODA_LASTFM_API_SECRET 환경 변수를 설정한 뒤 앱을 다시 시작합니다. 키를 저장소나 압축 파일에 넣지 마세요.
- 전송, 기기 연결, 가사, 노래 인식, 보컬 분리, 스크로블, 함께 듣기는 각각 외부 서비스, 네트워크, 별도 모델 또는 호환 장치가 필요할 수 있습니다. 다운로드는 이용 권한이 있는 콘텐츠에만 사용하세요.

비로그인 홈 피드가 비어 있으면 YouTube Music의 최신 발매작과 차트를 불러옵니다. 이 목록도 비어 있을 때는 공개 앨범을 몇 장 골라 보여줍니다. 이 경우 기본 선곡은 사용자의 청취 이력과 무관합니다.

## 기기 재생목록

- 로그인 없이 보관함에서 새 재생목록을 만들 수 있습니다. 곡의 더보기 메뉴 또는 재생 화면의 목록 추가 버튼을 눌러 저장할 목록을 선택하세요. 로그인 중에는 기기에 저장을 선택하면 됩니다.
- 대기열 더보기의 대기열 저장으로 현재 곡들을 새 목록에 담습니다. 공개 앨범이나 재생목록을 연 뒤 기기에 복사를 누르면 불러온 곡을 별도 목록으로 저장합니다. 같은 곡은 한 번만 저장됩니다.
- 보관함이나 왼쪽 목록에서 열고 재생하세요. 비로그인 상태에서 누른 하트는 이 기기의 좋아요 표시한 곡에 저장됩니다. 계정으로 로그인해도 기존 기기 목록은 남고, 계정과 자동 동기화되지 않습니다.
- 제목, 설명, 곡 정보와 순서는 프로필 폴더의 playlists.sqlite3에 보관합니다. 포터블을 업데이트할 때 기존 data 폴더를 유지하세요. 목록을 저장해도 음원은 다운로드되지 않으므로 스트리밍할 때는 인터넷이 필요합니다.

## Changes and distribution

Modified by Kixha's R.Q.H on 2026-12-22. Changes include transactional device playlists, guest likes, the CODA listening view, waveform and queue, optional extended player, public search fallback, Korean and English strings, Windows installer, independent profile, icons, protocol, downloads folder, Discord opt-in, Last.fm configuration and CODA update feed. The original Cargo package name, upstream documentation and other platform build files remain for source compatibility. Follow this document for Windows CODA.

The Windows updater reads releases.json in [Kixha-s-RQH](https://github.com/kimhapool/Kixha-s-RQH/tree/main/coda). It checks package size and SHA-256 before staging an update. Settings can disable automatic updates. Refer to PRIVACY.md for the underlying services. Installed profiles are under the roaming application data directory in CODA. Do not share profiles, logs or portable data folders.

Distributed under GNU GPL version 3 only. Copyright in the upstream software and bundled third-party materials remains with the respective authors. See LICENSE, the original README.md acknowledgements and individual component notices in the [complete corresponding source](https://github.com/kimhapool/Kixha-s-RQH/tree/main/coda/source).

## Build from source

Install stable Rust for x86_64-pc-windows-msvc, Visual Studio C++ build tools with the Windows SDK, LLVM with libclang, and optionally Inno Setup 6 with Korean language support. Run in PowerShell from the source directory.

    cargo test --release --locked
    .\build-coda.ps1 -Installer

Omit -Installer for the portable package only. The script writes packages to target\coda-dist. Signing certificates and service keys are not distributed.

Powered By Kixha's R.Q.H
