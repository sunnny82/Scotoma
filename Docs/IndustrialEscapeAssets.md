# 지하 탈출용 덕트·사다리 준비

2026-11-16 사용자 다운로드 두 개를 설치했다. 이 단계는 에셋 준비이며 `Entrance_Lobby`의 기존 배치·씬·패키지 설정은 변경하지 않았다. 향후 지하 2안은 16×14m 중앙 기계실과 양쪽 복구 구역, 기존 승강기 연결 및 정비덕트 복귀 구간으로 계획되어 있다.

## 원본 및 설치

- 다운로드: `Temp/Imports/Sketchfab/free_modular_air_duct_kit.zip`, `ladder_railing_and_flood_light_set_up.zip`.
- 크레딧: 사용자가 저장한 `Temp/Imports/Sketchfab/Credit the Creator.txt`, 원본 ZIP의 `license.txt`, `Docs/AssetCredits.md`를 함께 보존한다. 크레딧 문구 사본은 각 원본 폴더에도 있다.
- 원본: `Assets/ThirdParty/Sketchfab/ModularAirDuctKit`, `LadderRailingFloodLight`. ZIP 내 glTF·버퍼·텍스처는 그대로 유지했다.
- 파생 재질·메시: `Assets/_Project/Materials/IndustrialEscape`.
- 배치용 프리팹: `Assets/_Project/Prefabs/IndustrialEscape`.
- 재설치: `python Tools/prepare_escape_assets.py` → Unity `Scotoma > Map > Prepare Industrial Escape Assets`. 이미 준비된 Source_Layout.prefab이 있으면 다시 만들지 않는다.

## 구성 및 사용 범위

덕트는 메시 15개·총 19,537삼각형이다. 직선 I, T, X, 45도·90도 수평/수직 꺾임, 덮개와 연결 부품을 개별 프리팹으로 준비했다. 직선은 `ModularAirDuctKit/014_air_duct_I.prefab`이며 외형 범위 약 X=2.365/Y=1.2/Z=2.944m다. URP 양면 재질로 내부 벽·바닥·천장 표시를 미리보기에서 확인했다. 가까이 지나가는 내부 통로를 고려해 텍스처 최대 2K, 밉맵과 인스턴싱을 적용한다.

사다리·난간·작업등 전체 배치는 메시 86개·총 10,744삼각형이다. 전체 원본 배치를 보존한 프리팹 외에 사다리·보호 케이지·상단 부품 8개를 개별 프리팹으로 준비했다. 원본 센티미터 크기를 0.01배로 미터 단위로 변환했다. 기본 사다리 `078_Ladder_low_Ladder_Railing_FLight_Mat_0_0.prefab`의 외형은 약 폭 0.623m·높이 1.801m·깊이 0.239m다. 텍스처 최대 1K, 밉맵과 인스턴싱을 적용했다.

glTF의 금속도 B/거칠기 G를 URP 금속도 R/매끄러움 A로 변환했다. 원본 UV·노멀과 정적 메시를 보존하고 Unity 좌표계에 맞춰 삼각형 방향과 UV를 변환했다. 원본을 재저장하거나 별도 glTF 패키지를 설치하지 않는다.

이 프리팹은 시각용 준비 상태다. 이동용 충돌체·웅크리기·사다리 오르기·덕트 덮개 상호작용은 이후 배치와 함께 구현해야 한다. 높이 약 1.2m인 덕트 안을 현재 서 있는 플레이어가 그대로 걸어가는 것으로 간주하지 않는다. 모든 개별 프리팹은 바닥 중앙 기준으로 피벗을 정리했지만, 연결부 정렬은 실제 끝면을 확인해 배치해야 한다.

실제 씬 변경 전에는 기존 계단과 승강기 수직축·로비 복귀 위치를 에디터에서 확인한다. 원본 Source_Layout은 제작자의 전시 배치이므로 전체를 통째로 실제 맵에 넣지 않는다.

## 검증

Unity 컴파일 실패 없음·Play 모드 프레임 진행 확인. 프리팹 25개, 메시 101개를 실제 Play 상태에서 불러와 원본 삼각형 수·UV·노멀·재질·텍스처 연결과 밉맵·읽기 해제·해상도 설정을 확인했다. 미리보기에서 덕트 외형·내부와 사다리의 크기·재질을 검토했다. 검증 중 현재 콘솔 오류는 0건이며 기존 경고는 남아 있다.
