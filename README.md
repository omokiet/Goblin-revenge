# Goblin Revenge

Trò chơi hành động đi cảnh 2D (Beat 'em up) kết hợp bàn cờ (Boardgame) dành cho một người chơi trên Windows, phát triển bằng Unity 6 (`6000.6.0f1`).

Người chơi điều khiển Knight Goblin tung xúc xắc bốn mặt (`d4`) và sử dụng thẻ bài để di chuyển qua bàn cờ 31 ô chia làm ba hàng, thu thập đá nguyên tố cùng trang bị, vượt qua các phòng chiến đấu thời gian thực và hạ Boss King tại Ô 31.

## Tính năng chính

- Bàn cờ 31 ô chia ba hàng với 4 ô cố định (Ô 1 `Start`, hai ô góc dừng bắt buộc Ô 11 và Ô 21 `Heal + Shop`, Ô 31 `Boss`) và 27 ô còn lại xáo trộn độc lập theo từng lượt. Hỗ trợ 6 loại thẻ bài can thiệp bàn cờ (`Đột kích`, `Tìm nơi nghỉ`, `Tìm kho báu`, `Xáo trộn`, `Đổi hình dạng`, `Dọn đường`), tối đa 1 thẻ mỗi lượt.
- Chiến đấu hành động 2.5D gồm di chuyển 4 hướng, chạy nhanh, lướt né (`Dash`) miễn nhiễm sát thương tối đa 2 lượt dự trữ, chuỗi 4 đòn đánh nhẹ (`Light Attack`) và 2 đòn đánh nặng (`Heavy Attack`) có khả năng ngắt đòn thường và phá thế thủ (`Guard`).
- Hệ thống phát triển trong lượt chơi gồm 4 loại đá nguyên tố cấp 1 đến 3 (`Lửa`, `Băng`, `Độc`, `Điện`) kích hoạt độc lập trên đòn đánh, 3 trang bị rơi tỉ lệ 35% (`Mũ`, `Giáp`, `Găng tay`), cửa hàng tại Ô 11/21, Phòng thử thách (`No Damage`, `Timer`) và Phòng sự kiện.
- 5 loại quái vật (`Soldier`, `Archer`, `Tank`, `Jester`, `Draconic Knight`) phân bổ theo 9 đội hình Phòng quái và 6 đội hình Phòng thử thách, cùng Boss King hai giai đoạn tại Ô 31.
- Giao diện IMGUI tự co giãn theo khung tham chiếu `1920x1080`, bảng Hướng dẫn 6 mục đọc trực tiếp từ `ScriptableObject`, 3 bản nhạc nền và 38 hiệu ứng âm thanh.

## Phím điều khiển

| Ngữ cảnh | Phím / Thao tác | Chức năng |
|---|---|---|
| Màn hình chính | `Enter` / `Space` / Chuột trái | Bắt đầu lượt chơi mới |
| Màn hình chính | `H` | Mở / đóng bảng Hướng dẫn 6 mục |
| Bảng Hướng dẫn | `1`-`6`, `←` `→` (`A`/`D`), `ESC` | Chọn mục, chuyển trang và đóng bảng |
| Trên Bàn cờ | `Space` / Click xúc xắc | Tung xúc xắc `d4` (1 đến 4 bước) |
| Trên Bàn cờ | `C` | Mở bảng dùng thẻ bài |
| Trên Bàn cờ | `I` / `Tab` | Mở / đóng Túi đồ |
| Trên Bàn cờ | Rê chuột / Click trái | Xem thông tin ô; chọn ô mục tiêu khi dùng thẻ |
| Cửa hàng & Phần thưởng | `1`-`6` + `Enter` / Click | Chọn vật phẩm hoặc phần thưởng |
| Cửa hàng (Shop) | `R` / `ESC` | Làm mới danh sách hàng / Đóng cửa hàng |
| Trong Chiến đấu | `W`, `A`, `S`, `D` hoặc phím mũi tên | Di chuyển 4 hướng |
| Trong Chiến đấu | Giữ `Ctrl` | Chạy nhanh (Sprint) |
| Trong Chiến đấu | `Shift` | Lướt né (Dash) |
| Trong Chiến đấu | `J` / Chuột trái | Đánh nhẹ (chuỗi 4 đòn) |
| Trong Chiến đấu | `K` / Chuột phải | Đánh nặng (chuỗi 2 đòn, phá Guard) |
| Trong Chiến đấu | `ESC` / `P` | Tạm dừng trận đấu |

## Yêu cầu kỹ thuật và Chạy từ mã nguồn

- Engine: Unity `6000.6.0f1` (Universal RP 2D `17.6.0`, kèm module Windows Build Support)
- Hệ điều hành mục tiêu: Windows 10 / 11 (`1920x1080`)
- Hệ điều hành Android 8 (16:9)
- Packages chính: `com.unity.inputsystem` (`1.20.0`), `com.unity.ugui` (`2.6.0`), `com.unity.test-framework` (`1.8.0`)

### Các bước mở và chạy dự án

1. Cài đặt **Git LFS** trước khi clone repository (`.gitattributes` đã cấu hình sẵn LFS cho tài nguyên nhị phân):
   ```bash
   git lfs install
   git clone <repository-url>
   ```
2. Mở thư mục dự án bằng **Unity Hub** với phiên bản **Unity `6000.6.0f1`**.
3. Mở cảnh khởi đầu `Assets/_Project/Scenes/Boot/StartMenu.unity` và nhấn **Play** trong Unity Editor để chơi thử, hoặc vào `File > Build Profiles` để đóng gói bản chạy Windows (`GoblinRevenge.exe`).

## Kiểm thử tự động

Dự án sử dụng **Unity Test Framework (`1.8.0`)** với 13 bộ kiểm thử (91 ca `EditMode` và 2 ca `PlayMode`):

- Mở `Window > General > Test Runner` trong Unity Editor.
- Chọn tab **EditMode** hoặc **PlayMode** và nhấn **Run All**.

## Cấu trúc thư mục

```text
Assets/
├── _Project/
│   ├── Animations/     # Animator Controller và Animation Clips
│   ├── Art/            # Sprite và Texture 2D
│   ├── Audio/          # Nhạc nền (Music/) và hiệu ứng âm thanh (SFX/)
│   ├── Data/           # Cấu hình ScriptableObject (Cards, Enemies, Equipment, Stones, Tiles, Waves)
│   ├── Prefabs/        # Prefab bàn cờ, nhân vật, kẻ địch, phòng và giao diện
│   ├── Scenes/         # Boot/StartMenu.unity, Board/Board.unity, Rooms/Room01.unity, Rooms/Room02.unity
│   ├── Scripts/
│   │   ├── Runtime/    # Core/, Data/, Board/, Player/, Combat/, Enemies/, Rooms/, UI/
│   │   └── Editor/     # Công cụ dựng dữ liệu và scene trong Unity Editor
│   └── Tests/
│       ├── EditMode/   # 12 bộ Unit Test logic bàn cờ, kinh tế, chiến đấu, wave, AI
│       └── PlayMode/   # 1 bộ Integration Test cho Boss King
├── Scenes/             # Scene mặc định ban đầu (Main.unity)
└── Settings/           # Cấu hình URP 2D và Input System
```
