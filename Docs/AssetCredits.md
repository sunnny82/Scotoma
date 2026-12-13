# 외부 에셋 크레딧

## 2층 연구실 벽면 키패드 (2026-12-02)

- "Seguro Digital de Acceso - Security Entry Lock" by franciscomedina77. [모델 출처](https://skfb.ly/oxQsw)
- Creative Commons Attribution 4.0. [라이선스](https://creativecommons.org/licenses/by/4.0/)
- GLB를 Unity용 FBX로 변환하고 높이를 34cm로 맞췄다. URP 재질과 황색 표시등을 적용해 연구실 차단문 옆에 배치했다. 모델 폴더의 `CREDITS.txt`에도 출처를 기록했다.

## 3층 임상 연구실 시범 소품 (2026-11-22)

- "Microscope" by lionclaw0612 — https://sketchfab.com/3d-models/microscope-dd9e73d51edb43198bd40d0bbd2dd54e
  - Creative Commons Attribution 4.0: https://creativecommons.org/licenses/by/4.0/.
  - 원본: `Assets/ThirdParty/Sketchfab/Microscope`. 변경: 48cm 높이 보정, URP 재질 및 스페큘러/매끄러움 마스크, 사용 텍스처 최대 1K, 몸체 흰색 도장, 준비실 작업대 배치.
- "Laboratory Cabinet Storage | PBR Low poly | FREE" by Naked Singularity Studio — https://sketchfab.com/3d-models/laboratory-cabinet-storage-pbr-low-poly-free-6c5d3bde09dd4f55ad973d8429441190
  - Creative Commons Attribution 4.0: https://creativecommons.org/licenses/by/4.0/. 제작자 페이지의 NoAI 태그를 유지하며 생성형 AI 입력이나 학습에 사용하지 않는다.
  - 원본: `Assets/ThirdParty/Sketchfab/LaboratoryCabinet`. 변경: 높이 1.8m, URP 도장·유리 재질, 금속도/매끄러움 마스크, 사용 텍스처 최대 1K, 오른쪽 문을 닫은 정적 배치와 단순 충돌체.

두 원본 폴더의 `CREDITS.txt`에도 출처를 보관한다. 게임 배포용 크레딧에 제작자·모델 링크·라이선스·변경 사항을 반영한다. Lab Bench는 사용하지 않았다.

## 3층 실험실 추가 소품 (2026-11-22)

- "Syringe" by stfuaahil — https://sketchfab.com/3d-models/syringe-324b3ed0026940808db353c8c6d7450e
  - 라이선스: Creative Commons Attribution 4.0, https://creativecommons.org/licenses/by/4.0/.
  - 원본: `Assets/ThirdParty/Sketchfab/Syringe`. 변경: 길이 18cm 보정, 전용 URP 재질과 유리 표현, 텍스처 가져오기 최대 1K, 트레이 위 배치.
- "Hospital Stretcher" by Gunnar Correa — https://sketchfab.com/3d-models/hospital-stretcher-a74239ec0dfe454a906c339071855d87
  - 라이선스: Creative Commons Attribution 4.0, https://creativecommons.org/licenses/by/4.0/.
  - 원본: `Assets/ThirdParty/Sketchfab/HospitalStretcher`. 변경: 길이 2.1m 보정, 원본 텍스처를 사용하는 전용 URP 재질, 최대 1K 가져오기 설정, 투약실 배치.
- "Kitchen Sink" by HippoStance — https://sketchfab.com/3d-models/kitchen-sink-504248ed68e3480a807aced6f002b2d5
  - 라이선스: Creative Commons Attribution 4.0, https://creativecommons.org/licenses/by/4.0/.
  - 원본: `Assets/ThirdParty/Sketchfab/KitchenSink`. 변경: 방향과 폭 1.25m 보정, 금속도·매끄러움 마스크 패킹, 전용 URP 재질, 최대 1K 가져오기 설정, 세척대 프레임과 조합.

위 Sketchfab 세 소품은 각 원본 폴더에도 `CREDITS.txt`를 보관한다. 게임 배포용 크레딧에 제작자·모델 링크·라이선스·변경 사항을 함께 반영한다.

- `MedicalTrolley` (`Assets/_Project/Prefabs/Floor3/MedicalTrolley.prefab`, `M_MedicalTrolley.mat`):
  - **자체 제작 PBR 에셋으로 완전 교체 완료 (G2-01)**: 기존 외부 CGTrader 모델 의존 및 파손 참조 6건(3F·4F 각 3개)을 제거하고, 자체 생성 브러시드 스테인리스 PBR 텍스처 4종(`BaseColor`/`Normal`/`MetalSmooth`/`AO`)·고무 캐스터 재질·다중 파트 프리팹(`BoxCollider` 포함, 0.95m 실측 규격)으로 복구 완료. Git 저장소만으로 클린 클론·빌드가 완전히 자립합니다.

기존 Poly Haven의 Chemistry Set, Medical Box, Metal Office Desk, Worn Metal Rack, School Chair, Office Notepads, Stationery Supplies, Vintage Radio Transceiver를 3층에서도 재사용했다. 기존 컴퓨터·서류장 및 꺼진 모니터 메시·재질도 재사용했으며 해당 기존 크레딧을 유지한다.

## RetroStyle Games — Gas & Dash FREE

- 출처: https://assetstore.unity.com/packages/3d/environments/gas-dash-free-modular-gas-station-convenience-store-with-interio-422960
- 제작자: RetroStyle Games. 사용자가 My Assets에서 Download·Import한 무료 편의점 팩이며 Standard Unity Asset Store EULA를 따른다.
- 원본 경로: `Assets/RetroStyleGames/GasStation`. 원본 모델·프리팹·텍스처·공유 셰이더는 로컬에 보존하고 Git에는 GUID 메타데이터만 기록한다. 팀원은 같은 무료 팩을 각자 Asset Store에서 Import한다.
- 사용: Shelf 6개(양면 진열), ShopCounter·CashRegister 각 1개, IceFreezer 2개, SodaCan·FoodCan·WaterBottle 총 144개. 모두 정적 배치이며 데모 상호작용 스크립트는 사용하지 않는다.
- 변경: 전용 URP Lit 재질 복제, 기존 로비 분위기에 맞춘 색·광택 조정, 가구의 단순 충돌체와 소품의 무충돌 배치. 원본은 수정하지 않는다.

이 문서는 프로젝트 내부 출처 기록이다. 배포 전 게임 크레딧 또는 동봉 문서에도 아래 CC BY 표기를 반영한다.
아래 모델들은 `Entrance_Lobby`의 소품 외형에 사용했다. 라이선스 원문과 다운로드한 원본을 함께 보관한다.

## Sketchfab — CC BY 4.0

- "Desktop Computer" (https://skfb.ly/6RCNx) by Tytan is licensed under Creative Commons Attribution (http://creativecommons.org/licenses/by/4.0/).
  - 원본: https://sketchfab.com/3d-models/desktop-computer-561abc2fc95941609fc7bc6f232895c2
  - 경로: `Assets/ThirdParty/Sketchfab/DesktopComputer`
  - 변경: Unity URP 재질로 변환, 화면 부분 메시를 분리해 꺼진 재질 적용, 로비 책상에 맞춘 크기·위치 조정.
- "Old Filing Cabinet" (https://skfb.ly/o6V8Q) by Mik Santos is licensed under Creative Commons Attribution (http://creativecommons.org/licenses/by/4.0/).
  - 원본: https://sketchfab.com/3d-models/old-filing-cabinet-89729ff6718840d6a10e5ea20d6904ce
  - 경로: `Assets/ThirdParty/Sketchfab/OldFilingCabinet`
  - 변경: Unity URP 재질로 변환, 텍스처 가져오기 크기 제한, 접수대 뒤 배치에 맞춘 크기·방향 조정.
- "Simple Elevator with Animation" (https://skfb.ly/oDAsr) by lhaegy.fu is licensed under Creative Commons Attribution (http://creativecommons.org/licenses/by/4.0/).
  - 원본: https://sketchfab.com/3d-models/simple-elevator-with-animation-770488a2f94a453fb90a7445bda63cd0
  - 경로: `Assets/ThirdParty/Sketchfab/SimpleElevator`
  - 변경: 원본 GLB에서 닫힌 외부 문·프레임·버튼·표시부를 추출해 Unity 메시·프리팹으로 변환, URP 재질과 크기·방향 조정. 로비에서는 정적 외형으로 사용한다. 지하 복귀용 객실·손잡이·버튼·거울도 추출하고 객실 지붕 일부를 제거해 천장 비상구를 구성했다. 원본 애니메이션 GLB는 보존했다.

- "EC 135" (https://skfb.ly/67ZY7) by GRIP420, [Creative Commons Attribution 4.0](https://creativecommons.org/licenses/by/4.0/).
  - 원본: https://sketchfab.com/3d-models/ec-135-ec30f802c6ac43a8843948fbadb674d2
  - 경로: `Assets/ThirdParty/Sketchfab/EC135`.
  - 변경: URP 재질 변환, 텍스처 크기 조정 및 금속도·매끄러움 마스크 패킹, 옥상 착륙장에 맞춘 크기·배치, 로터 회전축 분리. 원본 FBX는 그대로 보존한다.

## Sketchfab — 지하 탈출 구간 준비 에셋 (2026-11-16)

- "Free modular air duct kit" (https://skfb.ly/ox98F) by Just8 is licensed under Creative Commons Attribution (http://creativecommons.org/licenses/by/4.0/).
  - 원본: https://sketchfab.com/3d-models/free-modular-air-duct-kit-42c2d823cc054268a0175380642c5cc8
  - 경로: `Assets/ThirdParty/Sketchfab/ModularAirDuctKit`. 사용자 다운로드 ZIP에서 glTF·버퍼·텍스처·license.txt를 보존했다.
  - 변경: 정적 glTF 메시의 좌표·삼각형 방향·UV를 Unity 형식으로 변환하고 직선·분기·꺾임 부품을 개별 프리팹으로 준비했다. URP Lit 재질과 금속도·매끄러움 마스크를 생성했다. 텍스처 가져오기 최대 크기 2K. 로비 복귀 덕트에 직선·90도 부품을 배치하고 내부 충돌 메시와 안쪽 노멀을 가진 렌더 메시·조명용 파생 재질을 만들었다. 원본은 보존했다.
- "Ladder, Railing and Flood Light Set Up" (https://skfb.ly/6UuUU) by Dumokan Art is licensed under Creative Commons Attribution (http://creativecommons.org/licenses/by/4.0/).
  - 원본: https://sketchfab.com/3d-models/ladder-railing-and-flood-light-set-up-c75451c06c09431b908790bce04d329d
  - 경로: `Assets/ThirdParty/Sketchfab/LadderRailingFloodLight`. 다운로드 license.txt의 제작자 표기는 DudleyLong (https://sketchfab.com/DudleyLong)이며 원문과 사용자가 저장한 현재 COPY CREDITS 문구를 모두 보존했다.
  - 변경: 정적 메시를 Unity 좌표로 변환하고 원본 센티미터 크기를 미터로 보정했다. 사다리·보호 케이지·상단 부품을 개별 프리팹으로 준비했다. URP Lit 재질과 금속도·매끄러움 마스크, 최대 1K 가져오기 크기를 적용했다. 승강기 객실 천장과 로비 복귀 지점에 사다리를 크기·방향 조정해 배치했다.

사용자가 `Temp/Imports/Sketchfab/Credit the Creator.txt`에 저장한 문구를 각 원본 폴더에도 복사했다. 원본 파일은 그대로 유지하며 파생 메시·재질·프리팹은 `Assets/_Project/Materials/IndustrialEscape`, `Assets/_Project/Prefabs/IndustrialEscape`에 둔다. 설치는 `python Tools/prepare_escape_assets.py` 다음 Unity 메뉴 `Scotoma > Map > Prepare Industrial Escape Assets`. 기존 준비 프리팹이 있으면 다시 생성하지 않아 수동 편집을 덮어쓰지 않는다.

## Poly Haven — CC0

라이선스: https://polyhaven.com/license

| 에셋 | 출처 | 사용·변경 |
| --- | --- | --- |
| Mounted Fluorescent Lights | https://polyhaven.com/a/mounted_fluorescent_lights | b·d 모델을 조합한 천장 등기구. URP 재질·발광·크기 조정. |
| Office Notepads | https://polyhaven.com/a/office_notepads | 접수대·대기석의 개별 메모장·서류 묶음. URP 재질 변환. |
| Stationery Supplies | https://polyhaven.com/a/stationery_supplies | 펜꽂이·펜·연필을 개별 배치. URP 재질 변환. |
| Modular Fire Escape | https://polyhaven.com/a/modular_fire_escape | 사용자 다운로드 1K FBX의 계단·발판·프레임을 사용. 벽 고정 돌출부를 제외하고 지하 계단 폭·경사에 맞게 복제 메시를 변형했다. 1K URP 재질과 전용 금속 마스크를 생성하고 난간·계단참·구조 지지대를 보강했다. 원본은 `Assets/ThirdParty/PolyHaven/modular_fire_escape`에 보존하며 `Tools/import_lobby_stairs.py`로 설치한다. |

기존 Poly Haven 책상·의자·화분 등의 출처와 배치는 `EntranceLobby.md`에 별도로 기록되어 있다.

## RetroStyle Games — Fab 다운로드 에셋

- 에셋: Turnstile Fare Gate 3D Model – Subway Vending Machine
- 제작자: RetroStyle Games
- 출처: https://www.fab.com/listings/8e96e3cc-c578-46af-a4fe-e3e72b292bc7
- 원본 다운로드: `rsg_ny_subway_station_gates_vending_fbx.zip`. Fab에서 받은 에셋의 이용 조건을 따른다.
- 현재 사용 부품: 오른쪽 게이트의 `Turnstile_Entrance_A` 2개(카드 리더기 포함), `Turnstile_Door` 1개, 음료·과자 자판기 각각 1개(`Vending_Machine_Water`, `Vending_Machine_Snacks`), 안내판 `Information_Stand` 1개, 호출 패널 `Help_Point` 1개. 이전 왼쪽 게이트는 비활성화해 보관했다. 원본 전시 바닥과 나머지 모델은 배치하지 않았다.
- 변경: URP Lit 재질로 변환, 금속도/매끄러움 마스크 패킹, 텍스처 최대 2K, 밝기·회전·배치 조정. 출입문은 열린 외형으로 사용한다.
- 안내판의 지하철 이미지 대신 자체 건물·방문객·직원 안내 문구와 종이 재질을 사용한다. 원본 메시·텍스처는 보존하며 자판기와 호출 패널의 유리는 별도 투명 재질로 연결했다. 모두 정적 외형이며 결제·호출 기능은 없다.
- 로컬 원본: `Assets/ThirdParty/RetroStyleGames/StaffGate`. 원본 FBX·텍스처와 파생 텍스처는 Git에서 제외하고 GUID가 있는 `.meta`만 보관한다. 팀원은 같은 팩을 받아 `Tools/import_staff_gate.py` → Unity의 `Prepare Lobby Staff Gate`와 `Prepare Lobby Amenities`로 설치한다. 이미 저장된 씬에는 배치 메뉴를 다시 실행하지 않는다.

## Factory props — Electrical shield

- 출처: https://marketplace.unity.com/packages/3d/props/electrical-shield-118266
- 제작자: Factory props. 사용자가 My Assets에 추가하고 Unity에 Import한 다운로드를 사용한다. 라이선스는 해당 에셋의 Standard Unity Asset Store EULA를 따른다.
- 사용: `Shield Metall rust`의 분전함·문·계기·스위치 모델. 정적 외형이며 원본 스크립트에 의존하지 않는다.
- 변경: 원본을 `Assets/ThirdParty/FactoryProps/ElectricalShield`에 GUID 유지 이동. 전기실 전용 URP Lit 복제 재질, 텍스처 가져오기 크기 제한, 실제 높이 1.6m, 문 105도 열기, 단순 충돌체 추가.
- 원본 FBX·재질·텍스처·프리팹·데모 씬은 로컬에만 보관하며 Git에는 메타데이터와 자체 제작물만 기록한다. `Tools/install_electrical_shield.py`와 전기실 준비 메뉴로 팀원별 다운로드를 설치한다.
- 기존 Poly Haven의 Modular Electric Cables, Modular Industrial Pipes 01, Metal Tool Chest, Mounted Fluorescent Lights를 함께 재사용한다. 해당 원본은 CC0이며 새로 다운로드하지 않았다.

## 4층 병상과 린넨실 소품

아래 모델의 원본은 모두 CC0 1.0이며, Unity용 메시·재질·텍스처는 `Assets/_Project/Materials/Floor4/WardDressing`에, 배치용 프리팹은 `Assets/_Project/Prefabs/Floor4`에 둔다.

- Innerscene의 병상 커튼은 레일과 천을 가져와, 천이 한쪽으로 걷혀 있는 형태로 8인실과 4인실의 천장에 맞췄다. [Privacy curtain and ceiling track](https://www.innerscene.com/tools/library/3d-parts/privacy-curtain-and-ceiling-track-0353bfbc)
- Innerscene의 병상 수납장은 원본 크기를 유지하고 플레이어 이동에 쓰는 상자 충돌체를 추가했다. [Patient bedside cabinet](https://www.innerscene.com/tools/library/3d-parts/patient-bedside-cabinet-19c0b99c)
- tevy의 접은 수건은 원본 LOD0 메시와 텍스처를 변환해 린넨실 선반과 분류대에 배치했다. [Folded Towel Stack](https://tevy.dev/models/folded-towel-stack)

## AmbientCG — CC0 1.0 (로비 장식 표면 재질)

- 라이선스: CC0 1.0 Public Domain Dedication (https://docs.ambientcg.com/license/)
- 원본 경로: `Assets/ThirdParty/AmbientCG/` (상세: `Assets/ThirdParty/AmbientCG/SOURCES.md`, 설치 도구: `Tools/import_lobby_sources.py`)
- 파생 URP 재질 경로: `Assets/_Project/Materials/EntranceLobby/Decor`
- 수록 에셋:
  - **Painted Plaster 017 (2K JPG)**: https://ambientcg.com/view?id=PaintedPlaster017
  - **Metal 032 (2K JPG)**: https://ambientcg.com/view?id=Metal032
- 변경: 원본 PBR 맵을 보존하고 Unity URP Lit 재질 및 금속도/매끄러움 마스크 텍스처를 파생 생성해 1층 로비·지하 전기실 마감에 사용.

## Dnk_Dev — PBR - Hospital Horror Pack. Free (Unity Asset Store EULA 증빙 확인 완료 — G6-01)

- 출처: https://assetstore.unity.com/packages/3d/environments/pbr-hospital-horror-pack-free-80117
- 제작자: DNK_DEV
- 로컬 경로: `Assets/Dnk_Dev/HospitalHorrorPack/`
- 설치: Unity Package Manager의 **My Assets**에서 v1.2를 설치한다. 공개 소스에는 참조 보존용 `.meta`를 기록하며, 원본 에셋은 개별 설치 후 `python Tools/scotoma_external_assets.py verify`로 확인한다.
- Unity `.meta` `AssetOrigin` 공식 임포트 증빙 (`P_BedBedding.prefab.meta`, `P_Med_box_01.prefab.meta`):
  - `licenseType: Store`
  - `productId: 80117`
  - `packageName: PBR - Hospital Horror Pack. Free`
  - `packageVersion: 1.2`
  - `uploadId: 725137`
- 라이선스 유형: **Standard Unity Asset Store EULA** (https://unity.com/legal/as-terms — 무료 Asset Store 패키지의 상업적 컴파일 게임 배포 허용, 별도 크레딧 의무 없으나 `THIRD_PARTY_NOTICES.txt` 및 인게임 크레딧에 투명 고지 반영).
- 4층 병동(`Floor4_PatientWard.unity`) 실제 사용 내역:
  - `P_BedBedding.prefab` (`PrefabInstance` 14개)
  - `P_Med_box_01.prefab` (`PrefabInstance` 1개)
- **상용 출시 전 라이선스 증빙 체크리스트 (G6-01 완료)**:
  - [x] Unity Asset Store 원본 패키지 페이지 URL 및 버전 확인 (`productId: 80117`, `PBR - Hospital Horror Pack. Free` v1.2)
  - [x] 라이선스 유형 확인 (`licenseType: Store`, Standard Unity Asset Store EULA 상업적 배포 허용 및 `THIRD_PARTY_NOTICES.txt`·인게임 크레딧 고지 완료)
  - [x] Unity Package Manager 공식 임포트 출처 메타데이터(`AssetOrigin: productId 80117 / uploadId 725137`) 검증 및 기록 완료 *(Steam 최종 제출 직전 개발사 Unity 계정의 My Assets 무료 획득 내역 PDF/스크린샷을 법무 아카이브에 함께 보관 권장)*

## 폰트 — SIL Open Font License 1.1

- **Scotoma Terminal** (`Assets/_Project/UI/Title/ScotomaTerminal.ttf`)
  - Noto Sans KR 서브셋 — © 2014-2021 Adobe (http://www.adobe.com/), Reserved Font Name 'Source'.
  - 라이선스: SIL Open Font License Version 1.1 (`Assets/_Project/UI/Title/FontLicense.txt`, 배포 동봉 `THIRD_PARTY_NOTICES.txt`에 전문 수록).

## 발걸음 효과음 — 2026-11-26

- 콘크리트 및 타일: "footstep-concrete.wav" by swuing (https://freesound.org/people/swuing/sounds/38873/), "Squeaky footstep.wav" by ceberation (https://freesound.org/people/ceberation/sounds/235524/). CC BY 3.0 (https://creativecommons.org/licenses/by/3.0/).
- 철판: "fboots on aluminum ladder 01" by Eelke (https://freesound.org/people/Eelke/sounds/462598/). CC BY 4.0 (https://creativecommons.org/licenses/by/4.0/).
- 위 세 종류는 congusbongus가 편집한 “Footsteps on different surfaces” 패키지(https://opengameart.org/content/footsteps-on-different-surfaces)의 배포 파일을 https://github.com/cxong/cdogs-sdl/tree/master/sounds/footsteps 에서 사용했다. 원본 클립 5개씩 선택하여 파일명과 Unity 재생 규칙을 변경했다.
- 매트: "FootstepsCarpet.wav" by MindlessTrails (https://freesound.org/people/MindlessTrails/sounds/509534/), CC0 1.0 (https://creativecommons.org/publicdomain/zero/1.0/). 공개 HQ 미리보기 녹음을 개별 발걸음 5개로 분리하고 모노 변환, 페이드, 피크 레벨 조정을 적용했다.

## 변이체 효과음 — Freesound CC0 1.0

원본은 [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/)이며, 게임용 음원은 `Assets/_Project/Resources/Audio/SFX/Monster`에 보관한다. 구간 편집, 모노 변환, 페이드 및 레벨 조정을 적용했다.

| 장면 | 원본 |
|---|---|
| A7에 숨어 있을 때 | [Masked_Breathing_Raspy_Loop — Mediasaur](https://freesound.org/people/Mediasaur/sounds/788055/) |
| 멈춰서 탐색할 때 | [Footstep screeching on concrete and asphalt — olivierklein](https://freesound.org/people/olivierklein/sounds/712789/) |
| 측면 시야로 플레이어를 발견할 때 | [Monster roar — colorsCrimsonTears](https://freesound.org/people/colorsCrimsonTears/sounds/537883/) |
| A2 문 충격 뒤 걸쇠가 떨릴 때 | [Locked_Door_Handle_Rattle_multiple — jcdecha](https://freesound.org/people/jcdecha/sounds/235473/) |
| 승강기 앞에서 발목을 두 번 끌 때 | [Shoe Sliding Across The Floor — Therealnoshoes](https://freesound.org/people/Therealnoshoes/sounds/650749/) |
| 승강기 문이 닫힌 뒤 | [Beast Breath — NearTheAtmoshphere](https://freesound.org/people/NearTheAtmoshphere/sounds/676477/) |
| 플레이어의 옷을 잡을 때 | [Fabric_Foley_1 — Mediasaur](https://freesound.org/people/Mediasaur/sounds/789038/) |
| 발차기와 얼굴이 덮치는 순간의 충격음 | [body_hit — insanity54](https://freesound.org/people/insanity54/sounds/276600/) |
| 얼굴이 덮치는 순간의 비명 | [Jumpscare Scream — Breviceps](https://freesound.org/people/Breviceps/sounds/587354/) |

## 다국어 폰트 (SIL Open Font License 1.1)
- **Noto Sans SC** (`Assets/_Project/Resources/Fonts/ScotomaUI_CJK_Regular.ttf`): © 2014–2021 Adobe (with Reserved Font Name 'Source'), SIL OFL 1.1. 일본어(`ja`) 및 중국어 간체(`zh-Hans`) UI·TMP SDF 폴백 렌더링에 사용.
