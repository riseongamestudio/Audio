# Lịch sử thay đổi

Người tích hợp đọc file này để biết hành vi của `com.riseon.audio.scene`.

## [Unreleased]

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

- Người tích hợp dùng Audio Core local cùng repo để có AudioPreviewOwner; người phát hành thay dependency file: bằng version Audio chứa API Editor này. Package version giữ 1.0.0 trong worktree chưa phát hành.