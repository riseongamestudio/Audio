# Lịch sử thay đổi

Người tích hợp đọc file này để biết hành vi của `com.riseon.audio.scene`.

## [Unreleased]

## [2.0.0] - 2026-12-07

### Thay đổi

- Dev tích hợp dùng Audio 2.0.0; người phát hành dùng major vì dependency tối thiểu loại Audio 1.x. Dev dùng API Scene music như hiện tại, không cần đổi bảng MusicOverride.

- Dev tích hợp cài `com.riseon.utils` tối thiểu 5.1.3 theo bản registry đã served.

- Dev tích hợp dùng các bản cùng đợt: `com.riseon.audio` 2.0.0.

- Dev tích hợp cài `com.riseon.serializables` 3.0.0 theo bảng dependency trong README.
- Dev dùng JSON với SerRef/EnumMap đăng ký converter có factory theo Serializables 3.0.0; dữ liệu settings Unity dùng serialization của Unity.

## [1.0.1] - 2026-12-06

### Sửa

- Lập trình viên mở nhãn Scene music dưới Audio; đường dẫn Project/RiseOn/Audio/Scene giữ nguyên cho link công cụ.
- Lập trình viên tạo bảng mới tại Assets/RiseOn/Audio.Scene/Resources/RiseOnAudioSceneSettings.asset; dự án có bảng cũ tự chuyển asset cùng meta đến đây nếu muốn theo bố cục chung, công cụ không tự di chuyển.
- Người cài đọc mỗi dependency một hàng và dùng Audio 1.1.1, Scene 2.0.0, Utils 5.1.1, Serializables 2.3.1 đã được kiểm cùng adapter; API game không đổi.

## [1.0.0] - 2026-12-05

### Thêm

- Lập trình viên ánh xạ SceneId → Music tại Project Settings > RiseOn > Audio > Scene; default MusicKey/None của Audio áp dụng cho scene không có dòng.
- Lập trình viên điều hướng bằng SceneSdk để đổi lớp nền dưới stack; additive load/unload và reload cùng SceneId giữ nguyên nền.
- Lập trình viên dùng Undo, picker scene từ build list hiệu lực và Music drawer/preview chung của Audio.
- Lập trình viên nhận lỗi cấu hình trong settings và khi build; Inspector, nút Check MusicOverride và build cảnh báo MusicOverride ở scene đã có dòng, kể cả object inactive.
- Người bảo trì chạy EditMode/PlayMode acceptance bằng fixture trong project thử riêng.

### Sửa

- Người cài import được metadata Unity trong project sạch; các file .meta kết thúc dòng đúng định dạng và giữ nguyên GUID.
- Người dùng Preview rời trang Scene sẽ dọn đúng phiên của trang trong Edit/Play, giữ preview cửa sổ khác và nhạc game.
- Lập trình viên di chuyển bảng phải đặt trực tiếp trong Resources; settings và build chặn đường dẫn có Resources key khác runtime.

### Yêu cầu tích hợp

- Cài Audio 1.1.0, Scene 1.0.0, Utils 5.0.0 và Serializables 2.3.0 từ registry RiseOn; không cần dependency Audio local.