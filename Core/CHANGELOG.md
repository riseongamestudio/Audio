# Lịch sử thay đổi

Người tích hợp đọc file này để biết hành vi và yêu cầu nâng cấp của `com.riseon.audio`.

## [Unreleased]

## [1.1.0] - 2026-12-05

### Nâng cấp

- Cài Utils 5.0.0 và Bootstrapper 2.0.0 từ registry RiseOn; lời gọi AudioSdk, key âm thanh và dữ liệu Audio giữ nguyên.

### Thêm

- Người viết adapter Editor dùng AudioPreviewOwner.Bind khi vẽ drawer và Stop khi rời trang để dọn đúng preview của trang, kể cả khi Project Settings window vẫn còn mở.

## [1.0.0] - 2026-12-05

### Thêm

- Lập trình viên dùng AudioSdk và AudioBootStep để khởi động rõ ràng, phát SFX 2D theo pool 6→12, cooldown theo resource, overflow DropNew/StealOldest và delay cancellable.
- Lập trình viên dùng Sfx/Music với SerNullable, typed GUID keys, MusicOverride và MusicHandle để giữ lifetime nhạc; hai source crossfade bằng LitMotion.
- Lập trình viên pause qua Utils Pause 1.0.0; volume 0 tắt tiếng, snapshot schema 1 và PlayerPrefs gộp ghi khi kết thúc thao tác.
- Lập trình viên dùng Project Settings > RiseOn > Audio, mixer mẫu, Apply/Refactor/Revert, preview, audit, build validation và analyzer AUD001.
- Người bảo trì dùng EditMode/PlayMode tests và bộ kiểm parity source/DLL trên .NET SDK 8.0.408.

- Người dùng preview/Debug chỉ nhả voice/entry do công cụ tự tạo; Starting voice giữ slot qua pause/resume, kể cả khi thời gian pause dài hơn clip.

### Sửa

- Lập trình viên build/Play chỉ bị chặn bởi dữ liệu Audio; validator âm level dùng defaults hiệu lực cùng quy tắc với runtime và từ chối ARC kế thừa Loop=true.
- Lập trình viên nghe thử field Sfx/Music trong Inspector Unity thường, gồm MusicOverride; đóng Inspector chỉ dọn preview của công cụ.
- Lập trình viên Alt+click foldout catalog, Playback và Setup để mở/đóng mọi mục con, gồm Options.
- Người bảo trì dùng static local functions cho helper chỉ phục vụ một hàm; analyzer DLL được rebuild cùng formatter.

### Yêu cầu tích hợp

- Người cài dùng Serializables 2.3.0 từ registry cho SerNullable và EnumMap; Audio không cần dependency local.