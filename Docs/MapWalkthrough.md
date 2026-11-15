# 맵 둘러보기

`Unity/Scotoma_Project/Assets/_Project/Scenes/Map_Blockout_A.unity` 씬에서 Play를 누르고 Game 화면을 클릭한다.

| 입력 | 동작 |
| --- | --- |
| W / A / S / D | 이동 |
| 마우스 | 시점 회전 |
| Esc | 이동 정지 및 마우스 해제 |
| Game 화면 좌클릭 | 이동과 시점 조작 재개 |
| R | 중앙홀 시작 위치로 복귀 |

`Map_Explorer`가 중앙홀에서 시작한다. 기존 `PlayerController`를 사용하며 이동 속도는 초당 3m, 충돌체는 높이 1.8m·반지름 0.3m, 카메라는 발 위치에서 1.65m 높이다. 몬스터나 목표 진행 관리자는 이 씬에 배치하지 않았다.

기존 `Hall_Review_Camera`는 비활성 상태로 보관했다. 고정 시점으로 확인하려면 Play를 멈춘 뒤 `Map_Explorer`를 끄고 이 카메라를 켠다. 다시 걸어보려면 반대로 설정한다. 두 카메라를 동시에 켜지 않는다.
