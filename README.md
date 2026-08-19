# JPEG Capture

Windows에서 전역 단축키로 화면 영역을 선택해 JPEG로 저장하거나 클립보드에 바로 복사하는 가벼운 캡처 프로그램입니다.

## 주요 기능

- `Ctrl + Shift + S`: 선택 영역을 JPEG로 저장
- `Ctrl + Shift + C`: 선택 영역을 클립보드에만 복사
- 두 전역 단축키를 프로그램에서 각각 변경
- 저장 전에 파일 이름과 저장 위치 지정
- 현재 저장 폴더 바로 열기
- 창을 닫아도 알림 영역에서 백그라운드 실행
- Windows 로그인 시 자동 백그라운드 실행 옵션
- 멀티 모니터 지원
- `Esc` 또는 마우스 오른쪽 버튼으로 캡처 취소

## 다운로드 및 실행

[최신 실행 파일](outputs/JpegCapture/JpegCapture.exe)을 내려받아 실행합니다. 별도 설치 과정이나 인터넷 연결은 필요하지 않습니다.

전체 배포 파일은 [JpegCapture.zip](outputs/JpegCapture.zip)에서 받을 수 있습니다.

Windows가 제작자를 확인할 수 없다는 경고를 표시할 수 있습니다. 이 프로젝트는 코드 서명 인증서를 사용하지 않습니다.

## 직접 빌드

Windows에 포함된 .NET Framework C# 컴파일러를 이용합니다.

```powershell
powershell -ExecutionPolicy Bypass -File .\work\build.ps1
```

빌드 결과는 `outputs/JpegCapture/JpegCapture.exe`에 생성됩니다.

## 기본 설정

- JPEG 품질: 92
- 기본 저장 폴더: `내 사진\JPEG Captures`
- 설정 파일: `%APPDATA%\JpegCapture\settings.ini`
- 자동 실행 설정: 현재 사용자 Windows 시작 프로그램 레지스트리

## 지원 환경

- Windows 10
- Windows 11

자세한 사용법은 [사용법.txt](outputs/JpegCapture/사용법.txt)를 참고하세요.
