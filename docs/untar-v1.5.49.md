# Tarkov Helper v1.5.49 · UNTAR Control / 겨울 이벤트

기준은 EFT 1.4.0.0.49581이다. [공식 패치 공지](https://store.steampowered.com/news/app/3932890/view/759583093144161401)는 5.7×28mm 조정을 명시한다. 아래는 [영어 위키 이전 탄도표](https://escapefromtarkov.fandom.com/wiki/Ballistics?oldid=369114)와 [갱신된 탄도표](https://escapefromtarkov.fandom.com/wiki/Ballistics?oldid=372464)를 비교하고 [버전별 게임 데이터](https://tarkov-changes.com/changes/1273)와 대조한 값이다.

| 탄약 | 피해량 | 관통력 | 방어구 피해 계수(%) |
|:--|--:|--:|--:|
| 5.7×28 SS190 | 49 → 47 | 37 → 42 | 43 → 45 |
| 5.7×28 L191 | 53 → 51 | 33 → 38 | 41 |
| 5.7×28 SS201 (신규) | 55 | 30 | 35 |
| 5.7×28 SB193 | 59 → 52 | 27 → 24 | 37 → 30 |
| 5.7×28 SS197SR | 62 → 64 | 25 → 20 | 22 |
| 5.7×28 R37.X | 81 → 78 | 11 → 14 | 9 → 12 |
| 5.7×28 SS198LF | 70 | 17 | 19 |
| 5.7×28 R37.F | 98 | 8 | 7 |
| 9×19 PBP gzh | 44 | 39 → 41 | 55 → 67 |

단일 숫자는 해당 항목 유지 또는 신규. 방어구 피해 계수는 실제 깎이는 내구도나 관통 확률이 아니다. SS198LF는 세 항목은 유지됐지만 탄도 계수는 0.233 → 0.15로 변경됐다. R37.X의 가벼운 출혈 보정은 +10 → +15%p로 변경됐다.

기존 몸통 방탄판의 등급·최대 내구도·재질은 해당 빌드의 변경 내역에서 차이를 찾지 못했다. 헬멧용 SLAAP 탄색은 5등급, 내구도 30을 유지하고 1.3 → 0.385 kg으로 경량화됐다. 검정·폴리지 그린·멀티캠도 추가됐다. [전체 데이터 비교](https://tarkov-changes.com/changes/1273/text)

## 헬퍼 반영 범위

- [시즌 2](https://escapefromtarkov.fandom.com/wiki/Season_2:_UNTAR_Control) 전용 게임 ID 25개를 분리한다. 그중 위키에 목표가 확인된 3개와 공통 8개를 제공한다. 신규 지역 End of the Line은 퀘스트의 지도 이름으로 인식하며 지도 이미지나 미확인 좌표는 추가하지 않는다.
- [Christmas Dinner (2026)](https://escapefromtarkov.fandom.com/wiki/Christmas_Dinner_(2026))의 재료 6종은 모두 FIR이다. 이전 동명 이벤트와 진행 기록을 합치지 않는다.
- [은신처](https://escapefromtarkov.fandom.com/wiki/Hideout) 트리 재료는 상시 시설과 분리한다. 활성화 여부는 갱신 때 [시설 목록](https://json.tarkov.dev/regular/hideout)으로 대조한다. 오프라인에서는 이번 겨울에만 한시적으로 표시한다. 이는 공식 종료일이 아니다.
- 로그에 대응하는 No One Walks Away from This Business의 목표는 위키 갱신 전까지 비워 둔다. 기존 계정의 초기화나 과거 시즌 진행 기록 삭제는 수행하지 않는다.
