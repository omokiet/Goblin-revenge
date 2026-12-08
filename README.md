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
3. **Đồng bộ `main` vào nhánh để xử lý conflict trước khi merge:**
   ```bash
   git fetch origin
   git merge origin/main
   ```
   - Nếu có conflict trên file Unity (`.unity`, `.prefab`, `.asset`), không tự đoán sửa tay trên YAML khi chưa hiểu rõ — mở Unity Editor kiểm tra lại reference/missing script sau khi resolve.
   - Chạy playtest nhanh trong Unity đảm bảo không lỗi compile trước bước tiếp theo.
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

### 5. Kiểm thử & Chất lượng code
- Logic độc lập cảnh (công thức sát thương DEF `K = 100`, tung xúc xắc `d4`, sinh map 31 ô, `Shuffle`, tính Max HP, điều kiện Wave) cần có Unit Test trong `Tests/EditMode/`.
- Luồng chuyển cảnh Bàn cờ ↔ Phòng phải bảo toàn trạng thái run (HP, Max HP, vàng, Stone, Card, trang bị, danh sách ô đã xóa).
- Giữ code đơn giản đúng phạm vi tính năng, không cài thêm package/plugin ngoài khi chưa cần thiết.
