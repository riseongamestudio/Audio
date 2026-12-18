# Lịch sử thay đổi

Người tích hợp đọc file này để biết hành vi và yêu cầu nâng cấp của `com.riseon.audio`.

## [5.0.3] - 2026-12-19`r`n`r`n### Fixed`r`n`r`n- Parse Unity 6.7 serialized EntityId values as 64-bit identifiers during authoring and build validation.`r`n`r`n## [Unreleased]

### Thay đổi

- Audio 5.0.0 dùng Core 7.0.0, Core Pause 2.0.0, Bootstrap 5.0.0 và Serialization 4.0.0; module Scene dùng major 4. Package ID Audio và GUID asset không đổi.
- SfxHandle công khai IsActive, SetGain(0..1), SetPitch(>0..3); đổi voice tại chỗ, giữ loop im lặng, kiểm session/generation và main thread.
- Catalog dùng tên key chỉnh trực tiếp trên foldout, giữ trạng thái theo GUID; sửa scope/indent trang Audio và mở cấu hình Bootstrap riêng.
- Analyzer nhận diện đúng các assembly Core, gồm RiseOn.Core.Renderer; AUD001 vẫn kiểm caller ngoài danh sách miễn.


## [4.0.0] - 2026-12-08


- Scene music dùng Scene major 3 cùng đợt: asmdef, UI range/Install, fixture và ma trận compile thống nhất; module không bị tắt ngầm khi nâng Scene.

### Thay đổi

- Dev cấu hình lịch boot theo profile của Bootstrapper 4.0.0; pack khai mặc định qua `CreateDefaults()` và giữ cấu hình nghiệp vụ riêng.
- Consumer nhận lỗi rõ khi chờ trước kích hoạt hoặc khi profile tắt step; dependency RiseOn khớp các version đã kiểm trong sandbox local.

## [3.0.0] - 2026-12-08

### Thay đổi

- Gộp Scene music vào `com.riseon.audio` 3.0.0, chỉ bật module khi cài `com.riseon.scene` major 2 và có hàng cấu hình; không khai dependency Scene hay trang settings riêng. Scene sai major hiện cảnh báo, thiếu pack có nút Install ở mục Scene music trên trang Audio.
- Cấu hình scene music thuộc authoring/runtime settings Audio, dùng GUID scene và Music của Audio để giữ giá trị khi gỡ/cài lại Scene. Module Debug giới hạn đúng major 3 đang hỗ trợ, có trạng thái/Install bên cạnh preview và cảnh báo khi sai major.
- Dùng Bootstrapper 3.1.0 và Serializables 3.0.1 đã được kiểm cùng bản này; API phát âm thanh lõi giữ nguyên.

### Sửa

- Rời trang Audio chỉ nhả preview do chính trang sở hữu; preview thay thế trong cùng cửa sổ và preview cửa sổ khác được giữ nguyên.
- Các hàng scene music chưa hoạt động không chặn audit/build của Audio khi thiếu Scene; giá trị vẫn được giữ để kiểm lại khi cài module.

### Loại bỏ

- Ngừng package `com.riseon.audio.scene`; Audio chỉ phát hành một package chứa module Scene music. Không có importer, công cụ chuyển asset hoặc shim cho package cũ.

- Dev tích hợp dùng Utils 6.0.0; compiler/scanner rename theo dõi tiến triển và hỗ trợ hủy theo contract của Utils.

## [2.0.0] - 2026-12-07

### Thay đổi

- Dev nâng cấp bỏ tham chiếu trực tiếp tới `OverflowPolicy`; enum này là chi tiết cấu hình nội bộ, không nằm trong tham số/kết quả API consumer. Dev chỉnh giới hạn voice qua trang Audio settings; dữ liệu enum đã serialize giữ nguyên giá trị. Người phát hành dùng major vì type public của 1.x được thu hẹp thành internal.

- Dev tích hợp cài `com.riseon.core` tối thiểu 5.1.3 để rename trong settings (Preview/Refactor/Undo qua CodeRename) chạy tiến trình phân tích bằng GC workstation, không vượt giới hạn 60 giây ở lần chạy đầu.

- Dev tích hợp cài `com.riseon.bootstrap` 3.0.1, `com.riseon.serialization` 3.0.0 theo bảng dependency trong README.
- Dev dùng JSON với SerRef/EnumMap đăng ký converter có factory theo Serializables 3.0.0; dữ liệu settings Unity dùng serialization của Unity.

## [1.1.1] - 2026-12-06

### Sửa

- Lập trình viên dùng handler audio duy nhất do Audio cung cấp; caller chỉ giữ IAudioPauseHandler.Pause, không tạo handler thứ hai.
- Lập trình viên nhận PAUSE004 cho ghi AudioListener.pause; AUD001 giữ kiểm playback/volume và miễn thao tác pause của adapter.
- Lập trình viên dùng Apply settings and keys, Refactor usages and apply settings và Revert unapplied settings theo phạm vi trên nút; rời trang có thay đổi chọn Apply/Discard, không hoàn tác source refactor.
- Lập trình viên Apply lại để sinh AudioKeys có gate Odin trước khi kiểm dự án không Odin.
- Người bảo trì chạy kiểm drawer với Inspector Unity thường cả khi Audio.Scene bổ sung Inspector MusicOverride.
- Người dùng Debug đọc lệnh bắt đầu bằng động từ trong nhóm Audio.
- Người cài dùng Utils 5.1.1, Utils.Pause 1.0.2, Bootstrapper 3.0.0 và Serializables 2.3.1 đã được kiểm cùng Audio; API Audio không đổi.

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
