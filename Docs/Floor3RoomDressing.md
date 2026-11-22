# 3층 실험실 방 기본 배치

2026-11-22, `codex/floor3-experiment-lab`.
대상 씬: `Assets/_Project/Scenes/Floor3_ExperimentLab.unity`.
새 배치는 `Floor3_Room_Dressing` 루트 아래 방 5개로 구분했다. 기존 벽·출입구·중앙 복도·서쪽 우회로는 유지한다.

| 방 | 기본 배치 |
| --- | --- |
| 약물 준비실 | 작업대 2개, 화학 실험도구, 주사기 트레이, 약병, 의료 카트, 서류 수납장, 선반, 작업 기록 |
| 투약 실험실 | 이동식 침대 2개, 침대 옆 의료 카트, 준비용 책상, 주사기·의료함·대상자 기록, 보조 의자 |
| 시료 보관실 | 철제 선반 5개, 높이가 다른 선반 위의 약병 12개와 의료함, 바닥에 둔 보급함. 두 출입구 사이 통로 유지 |
| 관찰·통제실 | 책상·컴퓨터·의자 각 2개, 대상자 기록 수납장, 무전기, 기록물과 필기구. 모니터는 기존 꺼진 화면 메시 재사용 |
| 세척실 | 이중 싱크와 속이 빈 받침 프레임, 하부 선반, 청결 장비용 작업대, 의료함·빈 병·점검 기록 |

가구 및 소품 그룹 76개, Renderer 262개, 단순 충돌체 24개를 추가했다. 작은 병·주사기·서류에는 충돌체를 추가하지 않았다.
기본 모델은 기존 재질을 재사용하며, 신규 모델은 전용 URP 재질과 1K 텍스처 가져오기 설정을 적용했다. 원본 텍스처의 파일 해상도는 보존한다.
신규 프리팹은 `_Project/Prefabs/Floor3`, 전용 재질은 `_Project/Materials/Floor3`에 저장한다.

## 새 다운로드

원본 ZIP은 `Temp/Imports`에 유지한다. 출처 및 크레딧은 [AssetCredits.md](AssetCredits.md)에 기록했다.

| 에셋 | 다운로드 ZIP | 설치 경로 | 크기 보정 |
| --- | --- | --- | --- |
| Syringe, stfuaahil | `Sketchfab/syringe.zip` | `Assets/ThirdParty/Sketchfab/Syringe` | 길이 18cm |
| Hospital Stretcher, Gunnar Correa | `Sketchfab/hospital-stretcher.zip` | `Assets/ThirdParty/Sketchfab/HospitalStretcher` | 길이 2.1m |
| Kitchen Sink, HippoStance | `Sketchfab/kitchen-sink.zip` | `Assets/ThirdParty/Sketchfab/KitchenSink` | 폭 1.25m, 싱크 테두리를 작업대 높이 0.9m에 매립 |
| Medical Trolley, Wyreframe | `CGTrader/MedicalTrolley/FBX.zip` | `Assets/ThirdParty/CGTrader/MedicalTrolley` | 높이 0.95m, 원본 LOD 4단계 유지 |

주사기의 원본은 약 3m 높이, 카트는 약 30cm 높이로 가져와져서 원본을 수정하지 않고 배치 프리팹의 변환으로 크기를 맞췄다.
싱크 및 카트의 금속도와 거칠기 텍스처는 URP용 금속도 R / 매끄러움 A 마스크로 패킹했다.

## 팀원 설치

Sketchfab 세 에셋은 CC BY 원본·텍스처와 크레딧을 함께 관리한다.
CGTrader 카트의 원본 FBX·텍스처·압축파일과 파생 마스크 PNG는 로컬 설치 대상으로 유지하고, 참조 GUID를 위한 `.meta`만 공유한다.

1. CGTrader Medical Trolley의 FBX ZIP을 직접 다운로드하여 `Temp/Imports/CGTrader/MedicalTrolley/FBX.zip`에 둔다.
2. 전체 재설치가 필요하면 Sketchfab ZIP 세 개도 위 표의 `Temp/Imports` 하위 경로에 준비한다.
3. 저장소 루트에서 `python Tools/prepare_floor3_sources.py`를 실행한다. Pillow가 필요하며 기존 원본 파일의 내용이 다르면 덮어쓰지 않는다. ZIP 내부 경로 이탈 및 심볼릭 링크를 거부한다.
4. Unity의 **Scotoma > Floor3 > Prepare Room Assets**를 실행한다. 준비된 프리팹이 있으면 다시 생성하지 않아 수동 편집을 유지한다.
5. 저장된 `Floor3_ExperimentLab` 씬을 연다. 배치 스크립트를 다시 실행할 필요는 없다.

## 검증

- 컴파일 성공, Play 전후 콘솔 오류 0건. 재컴파일 시 기존 도구의 구형 API 경고 및 계정 연결 경고가 남으며 이번 기능과 무관하다.
- Play 프레임 3,096에서 기존 CharacterController로 27개 경유점, 1,636회 이동을 수행했다.
- 점프 없이 방 5개·우회로 양 끝·시료 보관실 양쪽 출입구·도착 공간·비상계단 전실 왕복 통과.
- 중앙 복도 벽 충돌과 첫 조우 예정 지점까지의 직선 시야 유지.
- 재질 누락 0건, 메시 누락 0건, 방 경계를 침범하는 소품 0건. 통제실 수납장은 벽 안쪽으로 위치를 보정했다.
- 의료 카트 두 개 모두 Play에서 LOD 4단계 확인. 다섯 방을 카메라로 렌더해 크기·방향·설치 높이를 확인했다.

이 단계는 방의 기본 가구·소품 배치다. 괴물·키카드·퍼즐·층 이동 및 최종 조명 연출은 아직 연결하지 않았다.

이후 기존 시설과의 분위기 통일을 위해 벽·바닥·천장 마감 및 조명을 수정했다. 현재 표현은 [Floor3FacilityStyle.md](Floor3FacilityStyle.md)를 따른다.

방 내부와 상부 벽의 빈 공간을 보강한 후속 배치는 [Floor3RoomDetailExpansion.md](Floor3RoomDetailExpansion.md)에 기록했다.
