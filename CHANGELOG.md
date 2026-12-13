# Changelog

Mọi thay đổi đáng chú ý của dự án **Goblin Revenge** được ghi nhận theo dòng thời gian gần nhất.

---

## [Unreleased] — `feat/balance-combat-and-drops` (`2026-12-12`)

### Added
- **Màn hình bắt đầu – nút `HƯỚNG DẪN` (phím `H`):** bảng `TutorialPanel.cs` 6 mục (cốt truyện & mục tiêu, phím bấm bàn cờ/chiến đấu, thao tác bàn cờ, chức năng các ô/phòng, Stone, Card); `UiThemeSO` thêm `TutorialTiles`, `TutorialHero`, `TutorialDice`, `TutorialCrown` (gán sẵn trong `SO_UiTheme.asset` và trong `UiSetupBuilder`).
- Thêm kiểm tra 1-1 Tank che Archer, không Charge khi che Archer, đo khoảng cách chân `HeavySoldierEnemy` và kẹp đa giác `WalkableZone` trong `Assets/_Project/Tests/EditMode/TankGuardTests.cs`.
- Bổ sung helper dùng chung `CombatGeometry.ResolveWalkablePolygon`, `IsPointInPolygon`, `ClampPointToPolygon` trong `Assets/_Project/Scripts/Runtime/Combat/KingFlameWave.cs`.

### Changed
- **Cân bằng quái & Wave Spawner:**
  - Giảm HP/DEF (~20–25%) và giảm `40%` toàn bộ sát thương đòn đánh cho 5 quái thường/Elite (`SO_Enemy_{Soldier,Archer,Tank,Jester,DraconicKnight}.asset`, `GameDataAssetGenerator.cs`, script fallback).
  - Giảm số quái `SO_MonsterWaveTable.asset` (`ActiveCap = 6`, stagger `0.5s–0.75s`; tổng quái Row 1: `3/4/5`, Row 2: `6/6/7`, Row 3: `5/6/7`) và `SO_ChallengeWaveTable.asset` (Row 1 bỏ `DraconicKnight` ở Đợt 3, thay bằng `1 Tank + 1 Archer`).
- **Drop trang bị (`35%`):**
  - Nâng `DropRate`/`DropChance` lên `0.35` (`Mũ`, `Giáp`, `Găng tay`).
  - Thêm `pickupDelay = 0.45f`, `OnTriggerStay2D`, chặn rơi trùng món đang nằm trên sàn (`HasPendingPickupInScene`), delay `0.6s` trước `CollectAllInScene` khi thắng phòng, spawn drop tại chân quái, và kéo dài popup nhặt đồ lên `1.5s`.
- **AI Tank (`HeavySoldierEnemy.cs`):**
  - Giới hạn tối đa `1` Tank che `1` Archer qua bảng đăng ký `ArcherGuards`; Tank dư đánh độc lập.
  - Khi đang che Archer: chặn `Charge`, chỉ dùng `Shield Bash` hoặc `Slam`.
- **Boss King (`KingBoss.cs`, `SO_Enemy_King.asset`, `PF_BossKing.prefab`):**
  - Tăng độ khó: `950 HP`, `50 DEF`, `Speed 4.8/3.1`, tăng sát thương và rút cooldown các chiêu (`attackCooldown 0.95/0.65`, `Flame 38 / 5dps / CD 6s`, `Guard CD 7s / Riposte 42`, `Leap 72 / CD 10s`, `phase2AnimSpeed 1.25`).
- **Bàn cờ, Card & Event:**
  - Card "Đổi hình dạng" (`CardRules.GetChangeOptions`): loại bỏ `-HP` (`MinusHP`) và `-Card/Stone` (`MinusStoneOrCard`).
  - `EventRoom` (`BoardController.cs`): bỏ giới hạn mỗi event chỉ xuất hiện `1` lần trong run, cho phép lặp lại.

### Fixed
- **Boss King lọt chân khỏi map:** Kẹp đáy chân Boss trong đa giác `Wallablezone` tại `FixedUpdate`, `ThrustRoutine`, `LeapRoutine`; sửa `CombatGeometry.GetFootPoint` fallback đọc root trigger `Collider2D` để giữ đúng `footOffsetFromPivot` khi root `BoxCollider2D` đặt `isTrigger = true`.
- **Player Dash ra khỏi `WalkableZone`:** Bật `Continuous` trên `Player.prefab`; `PerformDash` dịch chuyển bằng `rb.MovePosition` + `rb.Cast` (vẫn lướt xuyên quái, trượt dọc tường) kèm kẹp tâm chân trong đa giác `WalkableZone` tại `FixedUpdate` và cuối Dash.
- **Tank AI đứng đẩy, không đánh sau khi Archer chết:** Đo `deltaToPlayer` theo `CombatGeometry.GetFootPoint` (`GetFootDeltaToPlayer`) thay cho tâm pivot (tránh lệch `-1.04` trục Y vượt `slamRangeY = 0.75`).
- **Tràn chữ UI:** Căn lại `hintCenter` trên `BoardHud.cs` / `Board.unity` + tách 2 dòng `IdleHint`; `ImGuiKit.OutlinedText` tự thu nhỏ `fontSize` vừa khung banner và chừa lề an toàn trong `ConfirmDialog.cs` (`CARD XÁO TRỘN (SHUFFLE)`).
- **Đồng bộ va chạm & prefab quái (từ Unity Editor):** Đổi `Soldier.prefab` sang `PF_Soldier.prefab`, cập nhật trigger collider trên `PF_Archer.prefab`, `PF_BossKing.prefab`, `PF_DraconicKnight.prefab` và `Room01.unity`.

---

## `2026-12-12` — Trên `main` (đến `73f6ed7`)

### Added
- **Âm thanh & Nhạc nền (`PR #22`, `5327d84`):** Thêm nhạc nền cho `StartMenu`, Bàn cờ và các phòng chiến đấu (`Music.cs`).
- **Boss King hoàn chỉnh (`PR #21`, `055f724`):** Hoàn thiện asset Boss King và các màn kết quả.
- **Kiểm thử & Sửa lỗi Combat (`6c5807c`):** Xử lý lỗi ưu tiên cao về combat/data và mở rộng EditMode tests.

### Fixed
- **Player Combo & Cooldown (`PR #23`, `e779064`):** Giảm cooldown finisher Light `0.2s`, Heavy `0.5s`, chỉ khóa Heavy sau combo 2 đòn.
- **Editor & Tài liệu (`73f6ed7`):** Gỡ `InitializeOnLoad` tự chạy trên builder, dọn `.meta` thừa và cập nhật `README.md`.

---

## `2026-12-11` — Trên `main` (`PR #19`, `PR #20`)

### Added
- **Hệ thống gameplay còn lại (`PR #20`, `2f56817`):** Thêm 6 Card bàn cờ, Shop, Phòng sự kiện (`EventRoom`), Boss King, màn Victory/Defeat và SFX.
- **Trang bị rơi (`PR #19`, `56a998e`):** Thêm `Mũ`, `Giáp`, `Găng tay`, cộng chỉ số trang bị và tỉ lệ rơi ban đầu `15%`.

---

## `2026-12-10` — Trên `main` (`PR #17`, `PR #18`)

### Added
- **Phòng thử thách (`PR #18`, `2883b7a`):** Thêm chế độ `No Damage` và `Timer` cùng `ChallengeWaveTableSO`.
- **Elite Draconic Knight (`PR #17`, `1e526e0`, `90e1e66`):** Thêm AI Draconic Knight, cầu lửa gây Bỏng, prefab, animation và EditMode tests.
