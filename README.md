# Goblin Revenge

Game **Beat 'em up 2D + Bàn cờ (Boardgame)** phát triển bằng **Unity 6 (`6000.6.0f1`)**.

## Tổng quan dự án

- **Core Gameplay:** Kết hợp di chuyển theo lượt trên bàn cờ **31 ô (3 Row)** bằng xúc xắc `d4` hoặc **Card** với các màn chiến đấu hành lang 2D thời gian thực (Light/Heavy combo, Dash, Stone hiệu ứng đòn đánh, Trang bị rơi từ quái).
- **Vòng lặp một run:** Bắt đầu tại Ô 1 (`Start`) với trạng thái trắng → đi qua các ô Phòng quái, Phòng thử thách (`No damage` / `Timer`), Phòng sự kiện, Heal/Shop (ô góc cố định 11 & 21) → hạ Boss King tại Ô 31 để thắng. Chết hết máu = thua cả run.
- **Môi trường & Packages chính:**
  - Unity `6000.6.0f1` (URP 2D `17.6.0`)
  - `com.unity.inputsystem` (`1.20.0`)
  - `com.unity.ugui` (`2.6.0`)
  - `com.unity.test-framework` (`1.8.0`)
  - Target build: **Windows 10/11 (`1920×1080`)**

---

## Cấu trúc thư mục

```text
Assets/
├── _Project/                       # Toàn bộ asset, code và dữ liệu của nhóm
│   ├── Animations/                 # Animator Controller (.controller) & Animation Clips (.anim)
│   │   ├── Board/
│   │   ├── Enemies/
│   │   ├── Player/
│   │   └── VFX/
│   ├── Art/                        # Sprite & Texture nguồn (giữ nguyên snake_case)
│   │   ├── Board/                  # Background, Dice, Pawn, Tiles
│   │   ├── Characters/             # Player, Soldier, Archer, HeavySoldier, Jester, DraconicKnight, BossKing
│   │   ├── Environments/           # Background hành lang chiến đấu
│   │   ├── Items/                  # Cards (Art, Frames, Full), Equipment, Pickups, Stones
│   │   ├── UI/                     # Buttons, HUD, Icons, Panels
│   │   └── VFX/                    # Hiệu ứng đòn đánh & trạng thái
│   ├── Audio/                      # Music/, SFX/
│   ├── Data/                       # Asset ScriptableObject (.asset)
│   │   ├── Cards/
│   │   ├── Enemies/
│   │   ├── Equipment/
│   │   ├── Stones/
│   │   ├── Tiles/
│   │   └── Waves/
│   ├── Prefabs/                    # Board/, Enemies/, Player/, Rooms/, UI/
│   ├── Scenes/                     # Boot/, Board/, Rooms/
│   ├── Scripts/
│   │   ├── Runtime/                # Core/, Data/, Board/, Player/, Combat/, Enemies/, Rooms/, UI/
│   │   └── Editor/                 # Công cụ hỗ trợ kiểm thử trong Editor
│   └── Tests/
│       ├── EditMode/               # Unit Test logic thuần (công thức DEF, d4, sinh map, Shuffle, Wave)
│       └── PlayMode/               # Flow Test chuyển cảnh & giữ trạng thái run
├── Scenes/                         # Scene khởi tạo mặc định (main.unity)
└── Settings/                       # Cấu hình URP 2D & InputSystem (không tự ý sửa/di chuyển)
```

---

## Quy định chung khi làm việc

### 1. Tổ chức Scene, Prefab & Tránh Conflict

- Chỉ làm việc trong `Assets/_Project/` theo đúng phân hệ phụ trách; hạn chế sửa chéo Scene hoặc Prefab dùng chung cùng lúc.
- Không di chuyển hoặc chỉnh sửa các asset hệ thống trong `Assets/Settings/` nếu chưa thống nhất với cả nhóm.
- Tách logic ra script nhỏ theo chức năng trong `Scripts/Runtime/<PhânHệ>/`; tránh nhét toàn bộ vào một file hoặc một Scene chung.

### 2. Dữ liệu dùng chung (`ScriptableObject`)

- Toàn bộ chỉ số cân bằng (HP, DEF, ATK, Speed, tỉ lệ rơi đồ, giá Shop, cấu hình Wave, hiệu ứng Stone/Card/Tile) phải tách ra `ScriptableObject` lưu tại `Assets/_Project/Data/`, không hardcode trong code.

### 3. Quy ước đặt tên

- **Tên file & thư mục:** Không dấu tiếng Việt, không khoảng trắng.
- **Sprites / Audio:** `snake_case` (ví dụ: `player_idle.png`, `tile_monster.png`).
- **C# Scripts / Folders / Classes:** `PascalCase` (ví dụ: `ArcherEnemy.cs`, `WaveSpawner.cs`).
- **Prefabs / ScriptableObjects / Scenes:** `PascalCase` kèm tiền tố phân loại khi cần (ví dụ: `PF_Jester.prefab`, `SO_Stone_Fire.asset`).

### 4. Quy tắc Git, Git LFS & File `.meta`

- **Không code trực tiếp trên `main`.** Mỗi chức năng, sửa lỗi hoặc hạng mục mới bắt buộc phải bẻ nhánh từ `main` mới nhất.
- **Chuẩn đặt tên nhánh (viết thường, không dấu, nối bằng `-`):**
  - `feat/<ten-chuc-nang>` — thêm chức năng mới (ví dụ: `feat/wave-spawner`, `feat/archer-jester`)
  - `fix/<ten-loi>` — sửa lỗi (ví dụ: `fix/jester-evade-boom`)
  - `refactor/<pham-vi>` — tối ưu/tái cấu trúc code
  - `test/<pham-vi>` — bổ sung hoặc sửa test
  - `chore/<pham-vi>` — cấu hình project, asset, tài liệu
- **Chuẩn commit (Conventional Commits):** `<type>(<scope>): <mô tả ngắn>` (ví dụ: `feat(enemy): add jester counter behavior`), commit nhỏ theo từng đầu việc.
- **Git LFS & File `.meta`:**
  - Cài đặt **Git LFS** trước khi clone/pull (`.gitattributes` đã cấu hình sẵn LFS và `unityyamlmerge`).
  - **Luôn commit file đi kèm `.meta` tương ứng.** Không xóa hoặc tự tạo file `.meta` bằng tay.
  - Không đổi tên hoặc di chuyển file đã có `.meta` trực tiếp trên File Explorer khi Unity chưa xử lý — hãy thực hiện trong cửa sổ **Project** của Unity Editor để giữ nguyên GUID.
  - Tuyệt đối không commit `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `Builds/`.

#### Hướng dẫn quy trình bẻ nhánh & merge tránh conflict

1. **Cập nhật `main` và tạo nhánh mới:**
   ```bash
   git checkout main
   git pull origin main
   git checkout -b feat/ten-chuc-nang
   ```
2. **Code và commit trên nhánh riêng (kèm `.meta`):**
   ```bash
   git status
   git add <file-va-file.meta>
   git commit -m "feat(scope): mo ta ngan gon"
   ```
3. **Đồng bộ `main` mới nhất về nhánh hiện tại trước khi test hoặc merge (`rebase`):**
   - Nếu đang có thay đổi chưa commit, lưu tạm bằng `stash` (hoặc `commit` trên nhánh riêng trước):
     ```bash
     git stash push -u -m "wip"
     ```
   - Chuyển về `main`, kéo code mới, quay lại nhánh làm việc và `rebase`:
     ```bash
     git checkout main
     git pull origin main
     git checkout feat/ten-chuc-nang
     git rebase main
     ```
   - Khôi phục lại thay đổi vừa lưu tạm (nếu bước đầu có `stash`):
     ```bash
     git stash pop
     ```
   - Nếu có conflict trên file Unity (`.unity`, `.prefab`, `.asset`), không tự đoán sửa tay trên YAML khi chưa hiểu rõ — giải quyết xong phải mở Unity Editor kiểm tra reference/missing script.
   - Chạy **EditMode Tests** và **Playtest** trong Unity đảm bảo không lỗi compile hay hỏng chức năng trước khi push.
   - *(Lưu ý: nếu nhánh đã `push` lên `origin` từ trước khi `rebase`, dùng `git push --force-with-lease`; không bao giờ `rebase` trực tiếp nhánh `main`.)*

4. **Push và Merge vào `main`:**
   - Cách chuẩn nhóm (khuyên dùng qua GitHub Pull Request):
     ```bash
     git push -u origin feat/ten-chuc-nang
     ```
     Tạo Pull Request trên GitHub vào `main`, review nhanh rồi bấm Merge và xóa nhánh sau khi xong.
   - Hoặc merge trực tiếp (khi được thống nhất):
     ```bash
     git checkout main
     git pull origin main
     git merge --no-ff feat/ten-chuc-nang
     git push origin main
     git branch -d feat/ten-chuc-nang
     ```

### 5. Màn hình bắt đầu & UI (Túi đồ, Menu thưởng)

- UI vẽ bằng IMGUI giống `BoardHud` (không cần Canvas), code trong `Scripts/Runtime/UI/`, kho đồ của run ở `Scripts/Runtime/Core/RunInventory.cs` (`BoardRunState.Inventory`).
- Sau khi pull, chạy menu **`Goblin Revenge/UI/Setup Start Menu + Board UI`**: tạo `Data/UI/SO_UiTheme.asset`, `Data/Rewards/SO_RewardPool.asset`, dựng `Scenes/Boot/StartMenu.unity` (đặt đầu Build Settings) và thêm object `GameUI` vào `Board.unity`. Chạy lại an toàn.
- Thêm Stone/Card mới vào `Data/` thì chạy `Goblin Revenge/UI/Refresh Reward Pool` để cập nhật bể thưởng.
- Phím: `I`/`Tab` mở Túi đồ trên bàn cờ, `ESC` đóng; Menu thưởng chọn bằng chuột hoặc phím `1–6` + `ENTER`.
- Nút **`HƯỚNG DẪN`** (phím `H`) ở màn hình bắt đầu mở bảng 6 mục (`Câu chuyện`, `Phím bấm`, `Bàn cờ`, `Ô & Phòng`, `Stone`, `Card`) – code ở `Scripts/Runtime/UI/TutorialPanel.cs`. Số liệu đọc từ ScriptableObject (Stone/Card qua `SO_RewardPool`, loại ô qua `SO_UiTheme.TutorialTiles`) nên tự cập nhật khi cân bằng lại; thêm loại ô mới thì chạy lại menu `Setup Start Menu + Board UI`.

### 6. Kiểm thử & Chất lượng code

- Logic độc lập cảnh (công thức sát thương DEF `K = 100`, tung xúc xắc `d4`, sinh map 31 ô, `Shuffle`, tính Max HP, điều kiện Wave) cần có Unit Test trong `Tests/EditMode/`.
- Test nhanh trận Boss: menu **`Goblin Revenge/Test/Test phòng Boss`** (hoặc nút trong `Goblin Tools`, không nằm trong Run All) mở `Room01` và vào thẳng trận Boss King. Bảng test trong game: `F1` bất tử, `F2` dừng AI, `F3` sang Phase 2, `F4–F8` ép đòn, `F9` hồi máu, `F10` hạ Boss, `F11` đánh lại, `F12` ẩn bảng. Không sửa scene; thoát Play sẽ mở lại scene đang làm.
- Luồng chuyển cảnh Bàn cờ ↔ Phòng phải bảo toàn trạng thái run (HP, Max HP, vàng, Stone, Card, trang bị, danh sách ô đã xóa).
- Giữ code đơn giản đúng phạm vi tính năng, không cài thêm package/plugin ngoài khi chưa cần thiết.
- Sau khi hoàn thành mỗi công việc của mình, đánh X vào checklist cho dễ theo dõi tiến trình

---

## Checklist công việc

### Khởi tạo & Dữ liệu dùng chung

- [x] Chốt phiên bản Unity (`6000.6.0f1`), cấu hình Git + LFS + `.gitignore`, tạo cấu trúc thư mục `Assets/_Project/`, quy ước đặt tên và sắp xếp asset pack
- [x] Chốt các điểm mở trong thiết kế (Boss King, điều kiện thua Phòng thử thách, xử lý trùng Stone Lv3 / Trang bị, cơ chế Wave lần 3)
- [x] Tạo `ScriptableObject` dùng chung: Quái, Stone, Card, Loại ô bàn cờ, Trang bị, Wave

### Vertical Slice (`Start → Phòng quái → Thắng → Về bàn cờ`)

- [x] Bàn cờ 31 ô, quân cờ, animation xúc xắc `d4` và di chuyển theo số bước
- [x] Sinh map ngẫu nhiên theo 3 Row; cố định ô `1`, `11`, `21`, `31`; dừng tại ô góc `11`/`21` rồi đi tiếp
- [x] Nhân vật chính: di chuyển WASD, Light 4 đòn, Heavy 2 đòn, Dash, công thức DEF (`K = 100`) và Animator
- [x] Quái `Soldier` (chém kiếm, Guard CD `4s`, bị Heavy phá Guard stun `2s`) và phòng quái đầu tiên
- [x] Chuyển cảnh Bàn cờ ↔ Phòng, giữ nguyên HP, vàng, vật phẩm và xóa ô đã hoàn thành

### Nội dung chính (`Must` & `Should`)

- [x] Menu thưởng `1/6` (3 Stone + 3 Card)
- [x] Quái `Archer` (nỏ tầm xa, dao áp sát, Rapid Fire) và `Jester` (lao tới ôm bom, bị Counter rơi bom + stun `2s` + bỏ chạy, Evade trục Y tự nổ)
- [x] Quái `Tank` (tối đa `1` Tank che trước `1` `Archer`: lúc che không dùng Charge, chỉ dùng `Shield Bash` hoặc `Slam`; hết `Archer` dùng `Slam` + `Charge CD 15s`) và `Draconic Knight` (bổ rìu Unblockable, Fireball CD `8s`)
- [x] Wave Spawner theo Row & lần vào (giãn cách `0.5s–0.75s`, giới hạn `6` quái sống đồng thời)
- [x] Đủ 4 Stone (`Lửa`, `Băng`, `Độc`, `Điện`) × `Lv3`, hoạt động độc lập và nâng cấp khi nhặt trùng
- [x] 6 Card cơ bản (3 Card đáp vào ô + `Xáo trộn`, `Đổi hình dạng` bỏ `-HP`/`-Card/Stone`, `Dọn đường`; giới hạn `1 Card/lượt`)
- [x] Ô `Heal + Shop` (`+20%` Max HP, 6 món `15` vàng, reroll miễn phí lần đầu rồi `2` vàng) và các ô nhỏ (`+Vàng`, `-HP` giữ tối thiểu `1`, `+Stone/Card`, `-Stone/Card`)
- [x] Phòng thử thách: `No damage` và `Timer` (thắng nhận `30` vàng + chọn `1/6`)
- [x] Trang bị rơi `35%` (`Mũ` +50 Max HP, `Giáp` +20 DEF, `Găng` +7 ATK)
- [x] Boss `King` tại Ô 31 (đủ 2 pha, vào `Room01`)

### Feature Freeze & Tích hợp

- [x] Phòng sự kiện (2 event đổi máu ↔ Card/Stone, cho phép từ chối và lặp lại trong run)
- [x] Ghép toàn bộ hệ thống chơi thông suốt 1 run từ Ô 1 đến Ô 31 (**Feature Freeze**, ngừng thêm tính năng mới)

### UI, Audio/VFX & Cân bằng

- [x] Hoàn thiện HUD (thanh máu, vàng, kho Stone/Card/Trang bị), hiệu ứng trúng đòn VFX và âm thanh chính (SFX + nhạc nền Main Menu / Board / Combat)
- [x] Cân bằng chỉ số, wave spawn, AI Tank 1-1 Archer, Boss King, drop trang bị `35%`, kẹp `WalkableZone` cho Player/Boss và sửa tràn chữ `BoardHud`/`ConfirmDialog`
- [ ] _(Tùy chọn - Could)_ Dev/Test mode, Quiz, Event Buff/Debuff

### Playtest & Sửa lỗi

- [ ] Chạy kiểm thử toàn bộ test case (`TB`, `TC`, `TS`, `TR`, `TT`, `TD`, `TG`, `TU`) và EditMode/PlayMode Test
- [ ] Sửa dứt điểm lỗi `Blocker` và `Major` (đạt tối thiểu `90%` test case mục `Must`)

### Build & Bàn giao

- [ ] Build bản Windows (`1920×1080`), test chạy liên tục 10 phút không crash
- [ ] Quay video gameplay dự phòng, hoàn thiện báo cáo và slide thuyết trình
