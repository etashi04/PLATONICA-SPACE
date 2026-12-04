# PLATONICA SPACE 한국어 패치

Steam판 **PLATONICA SPACE** 비공식 한국어 패치 저장소입니다.

현재 정식 배포 버전은 `v1.0.2`이며 Steam 앱 ID `3846480`, 게임 빌드 `25608431`, Windows x64 환경에서 확인했습니다.

[Steam 공식 상점](https://store.steampowered.com/app/3846480/)

<img width="850" height="478" alt="image" src="https://github.com/user-attachments/assets/bf2a6947-8cf4-4ed4-b56b-e7f03f53bce3" />
<img width="850" height="478" alt="image" src="https://github.com/user-attachments/assets/dc3ed09c-4b05-4a15-8c5f-951abd24bcc3" />

## 배포본

[최신 릴리스](https://github.com/etashi04/PLATONICA-SPACE/releases/latest)에서 다운로드할 수 있습니다.

- `PLATONICA_SPACE_Korean_Patch_v1.0.2.zip`: GUI 설치기를 통한 자동 설치·원본 복구
- `PLATONICA_SPACE_Korean_Patch_Manual_v1.0.2.zip`: 게임 실행 파일이 있는 폴더에 직접 복사
- `SHA256SUMS.txt`: 배포 ZIP 무결성 확인용 체크섬

## 자동 설치

0. 게임을 종료한 상태에서 진행해 주세요.
1. Steam을 종료합니다. 자동 설치 ZIP을 모두 압축 해제합니다.
2. `플라토니카 스페이스 한국어 패치 v1.0.2.exe`를 실행합니다.
3. 자동으로 찾은 게임 경로를 확인하고 **검사 → 한국어 패치 설치**를 누릅니다. 경로를 찾지 못하면 `platonica-space.exe`가 있는 폴더를 직접 선택합니다.
4. Steam에서 게임을 실행합니다. 첫 실행은 평소보다 오래 걸릴 수 있으므로 잠시 기다려 주세요.

## 수동 설치

0. 게임을 종료한 상태에서 진행해 주세요.
1. 수동 설치 ZIP을 모두 압축 해제합니다.
2. Steam 라이브러리에서 **게임 우클릭 → 관리 → 로컬 파일 탐색**으로 게임 폴더를 연 뒤 Steam을 종료합니다.
3. 기존 모드가 있다면 덮어쓸 모드 파일과 세이브를 게임 폴더 밖에 백업합니다.
4. 압축을 푼 모든 파일과 폴더를 `platonica-space.exe`가 있는 경로에 복사하여 병합·덮어씁니다.
5. Steam에서 게임을 실행합니다. 첫 실행은 평소보다 오래 걸릴 수 있으므로 잠시 기다려 주세요.

## 복구

- 자동판: 게임 종료 후 같은 설치기에서 게임 폴더를 선택하고 **원본으로 돌아가기**를 누릅니다. `.platonica-space-korean-patch` 폴더는 복구 전까지 보존해 주세요. 자동판의 복구 기능으로는 수동 설치한 패치를 제거할 수 없습니다.
- 수동판: 게임을 종료하고 최신 세이브와 필요한 모드를 게임 폴더 밖에 보관합니다. 한국어 패치만 제거하려면 `BepInEx/plugins/KR.LanguageFontPoc` 폴더를 삭제합니다. 함께 설치한 구동 파일까지 제거하려면 수동판에서 추가한 파일을 제거하고 설치 전 백업을 복원합니다. 다른 모드가 사용하는 파일은 보존하세요. 백업한 원본이 없다면 게임 폴더 안의 파일을 모두 삭제한 뒤, **Steam 속성 → 설치된 파일 → 게임 파일 무결성 검사**로 원본을 다시 다운로드합니다. 원본 파일을 덮어쓰거나 무결성 검사만 하면 추가된 패치 파일이 남을 수 있습니다.

## 오류 해결

### 스마트 앱 컨트롤 차단

이 패치의 설치 EXE와 일부 DLL은 디지털 서명이 없어 Windows 스마트 앱 컨트롤에서 차단될 수 있습니다.
**설치기만 차단되면 수동 설치판**을 이용하세요. 게임이 불러오는 패치 DLL 자체가 차단되면 수동판으로도 해결되지 않습니다.

스마트 앱 컨트롤이 차단 원인이라면 다음 경로에서 설정을 변경할 수 있습니다.

1. **Windows 보안**을 엽니다.
2. **앱 및 브라우저 컨트롤 → 스마트 앱 컨트롤 설정**으로 이동합니다.
3. 설정 변경을 선택한 경우 **끄기**로 바꾼 뒤, 차단됐던 설치기 또는 게임을 다시 실행합니다.

> 끄면 PC 전체의 앱 실행 보호 수준이 낮아집니다. 설정 화면의 재활성화 안내와 [Microsoft 공식 안내](https://support.microsoft.com/ko-kr/windows/security/threat-malware-protection/smart-app-control-frequently-asked-questions)를 확인하고 변경 여부를 판단하세요.
>
> 문제가 계속되면 [이슈](https://github.com/etashi04/PLATONICA-SPACE/issues)에 패치 버전, 오류 문구·파일명, 재현 방법과 화면 캡처를 남겨 주세요. 게임 내 문제는 장·장면과 앞뒤 대사도 적고, 사용자 이름과 개인 경로는 가려 주세요.

## 주의

- **원작자·개발사·배급사와 무관한 비공식 한국어 팬 패치입니다.**
- 게임 업데이트 후 호환되지 않을 수 있습니다.
- 배포 파일은 `SHA256SUMS.txt`로 무결성을 확인할 수 있습니다.
- 게임 원본 자산과 실행 파일은 저장소에 포함하지 않습니다.
- 게임 업데이트 후 일부 문장이 원문으로 표시될 수 있습니다.
- 한국어 폰트 자산은 Noto Sans KR을 기반으로 하며 SIL Open Font License 1.1을 따릅니다. [OFL-1.1.txt](OFL-1.1.txt)를 확인하세요.
- 게임 원본 파일과 저장 데이터는 패치 설치 대상에 포함되지 않습니다.
