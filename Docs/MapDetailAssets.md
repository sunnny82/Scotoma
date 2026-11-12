# 시설 디테일 에셋 설치와 배치

시설 씬은 `Unity/Scotoma_Project/Assets/_Project/Scenes/Map_Blockout_A.unity`다. 각 방의 `Environmental_Detail` 그룹에서 사용 흔적, 표면 자국, 작은 소품을 관리한다.

## 팀원이 새로 받았을 때

이번 소품 팩의 동봉 라이선스는 원본 파일을 공유하거나 완성된 프로젝트 밖에서 재배포하는 것을 제한한다. 원본 모델·텍스처와 여기서 만든 패킹 텍스처는 `.gitignore`로 제외했다. Git에는 참조를 유지할 `.meta`, 프로젝트 재질, 배치, 설치 도구만 포함한다.

각자 다음 두 무료 팩을 내려받는다.

- [Free Surface Decals – 5 PBR Decals](https://taproot-solutions-llc.itch.io/free-surface-decals): `FreeSurfaceDecals5Pack.unitypackage`
- [Free Street Litter Sampler](https://www.fab.com/listings/ac54468d-10f8-4498-b062-991daf114dfd): FBX ZIP인 `freestreetlittersampler_fbx.zip`

설치 순서:

1. 두 파일을 저장소의 `Temp/Imports/PolyHaven/`에 둔다.
2. 저장소 폴더에서 `python Tools/import_map_detail_sources.py`를 실행한다. 다른 위치에 두었다면 `--sources "다운로드 폴더"`를 지정한다.
3. Unity에서 임포트가 끝나면 **Scotoma → Map → Prepare Detail Materials**를 실행한다.
4. 씬을 연 뒤 분홍색·누락된 모델·재질이 없는지 확인한다.

설치 도구는 압축 경로 이탈과 심볼릭 링크를 거부한다. 기존 파일의 내용이 다르면 덮어쓰지 않는다. Git에 있는 메타데이터가 우선하므로 모델과 텍스처의 참조 GUID가 유지된다. 소품 재질은 URP/Lit이며, 금속도 R과 매끄러움 A를 패킹한다. 정상적으로 끝나면 텍스처는 읽기 전용으로 돌아간다.

## 배치 원칙

- 연구실·기록실: 서류와 작업 흔적, 준비실: 시료 작업 흔적.
- 발전실·설비실: 수리·그을음·배관 흔적, 부품실: 재고 정리 흔적.
- 격리실·세척실: 병상 기록·배수구 오염, 보안실: 교대 기록, 직원실: 휴게 흔적.
- 문·중앙 동선은 유지한다. 종이와 작은 쓰레기는 이동을 막는 충돌체를 추가하지 않는다.
- 새 소품에는 크기가 화면 높이의 0.8%보다 작아지면 생략하는 LOD를 적용한다. 높은 정밀도의 작은 모델을 먼 거리까지 그리지 않기 위한 설정이다.
- 벽 자국은 기존 평면 벽에 붙인 투명 쿼드다. 투사형 Decal Renderer Feature나 렌더링 전역 설정은 추가하지 않았다.
- 서류 텍스처와 먼지 셰이더는 프로젝트 자체 제작이다. 먼지는 Unity 기본 ParticleSystem 세 개를 재사용하며, 총 최대 54개로 제한한다. 외부 먼지 패키지의 코드에 의존하지 않는다.
- 먼지 재생을 위해 Unity 내장 `com.unity.modules.particlesystem` 모듈을 활성화했다.

가구·벽·소품의 배치를 바꾼 뒤에는 [맵 최적화 갱신 절차](MapOptimization.md)에 따라 가림 데이터를 다시 생성한다.
