# RiseOn Audio Scene

Lập trình viên Unity dùng `com.riseon.audio.scene` để chọn nhạc nền theo `RiseOn.Scene.SceneSdk.Current`. Lập trình viên cấu hình một bảng `SceneId → Music`; Audio giữ quyền phát nhạc và quản lý stack.

## Mục lục

- [Yêu cầu](#yêu-cầu)
- [Cài đặt](#cài-đặt)
- [Tổng quan](#tổng-quan)
- [Hướng dẫn nhanh](#hướng-dẫn-nhanh)
- [Thành phần](#thành-phần)
- [Lịch sử thay đổi](#lịch-sử-thay-đổi)
- [Giấy phép](#giấy-phép)

## Yêu cầu

| Người cài cần | Phiên bản / mục đích |
|---|---|
| Unity | 6000.3 |
| Odin Inspector | Mọi assembly RiseOn yêu cầu Odin; Inspector và settings dùng drawer chung |
| RiseOn Audio | bản local cùng repo; nhạc nền, default MusicKey/None, stack nhạc và API dọn preview theo owner |
| RiseOn Scene (`com.riseon.scene`) | 1.0.0; SceneId, Current và điều hướng scene |
| RiseOn Utils (`com.riseon.utils`) | 4.1.0; Editor controls, Undo và deferred save |
| Serializables (`com.riseon.serializables`) | 2.3.0; Gain tùy chọn của Music |

## Cài đặt

Lập trình viên đang phát triển thêm `"com.riseon.audio.scene":"file:D:/Unity/Projects/Audio/Scene"` vào dependencies của `Packages/manifest.json`. Lập trình viên dùng Git có thể cài `https://github.com/riseongamestudio/Audio.git?path=/Scene`; Audio dùng bản local cùng repo vì adapter cần API Editor AudioPreviewOwner chưa phát hành; các dependency còn lại dùng version trong package.json. Người phát hành đổi dependency Audio sang version phát hành chứa API này.

Lập trình viên khai registry cho các dependency:

```json
{"scopedRegistries":[{"name":"RiseOn","url":"https://upm.riseongamestudio.com","scopes":["com.riseon"]},{"name":"OpenUPM","url":"https://package.openupm.com","scopes":["com.annulusgames","com.cysharp"]}]}
```

Lập trình viên giữ nguyên các dependency và registry khác trong manifest hiện có. Lập trình viên cài Odin từ Asset Store vì UPM không tự tải Odin.

Người bảo trì dùng mục khai báo version sau khi chuẩn bị phát hành; bản triển khai hiện tại cài qua local/Git ở trên.

<!-- riseon:self-install -->
```json
{"dependencies":{"com.riseon.audio.scene":"1.0.0"}}
```
<!-- /riseon:self-install -->

## Tổng quan

Lập trình viên mở **Project Settings > RiseOn > Audio > Scene** hoặc **RiseOn/Audio/Scene settings**. Nút **Create scene music table** tạo asset `Assets/RiseOn/Audio/Scene/Resources/RiseOnAudioSceneSettings.asset`; mở trang không tạo dữ liệu.

Lập trình viên dùng nút **+** để chọn một scene trong build list hiệu lực chưa có dòng; mỗi dòng giữ SceneId theo GUID và Music có resource cùng Gain tùy chọn. Lập trình viên đổi tên hoặc chuyển scene vẫn giữ mapping nếu giữ file `.meta`. Lập trình viên dùng Ctrl+Z để hoàn tác sửa, thêm, xóa hoặc đổi thứ tự; settings lưu qua deferred save. Lập trình viên dùng Alt+click thanh Scene music để mở/đóng field con.

Lập trình viên bật và cấu hình Audio boot cùng các bước boot của Scene tại trang của từng package. Adapter tự đăng ký `AudioSdk.ObserveReady` trước scene đầu tiên và gắn bộ theo dõi vào Audio manager sau khi Audio sẵn sàng. Adapter không có API game hoặc boot step riêng, không khởi tạo Audio từ getter/Awake.

Lập trình viên nhận nền theo Current hiện có dù Audio boot trước hay sau Scene. Bộ theo dõi đọc Current.Id mỗi frame vì Scene 1.0.0 chưa có sự kiện CurrentChanged; nền cập nhật trong lần Update kế tiếp sau khi Current đổi và đã loaded. Lập trình viên dùng LoadAdditive/Unload additive giữ nguyên nền vì Current.Id không đổi; reload cùng SceneId cũng không khởi động lại nền.

Lập trình viên để scene không có dòng dùng **default MusicKey/None của Audio**. Lập trình viên cần resource hợp lệ cho mỗi dòng; resource trống không có nghĩa là None. Editor báo lỗi dòng trùng, scene thiếu/disabled, resource thiếu, Gain ngoài [0,1] và ARC sai profile Music; build bị chặn. Runtime chụp bảng khi Audio Ready; sửa trong Play chỉ áp dụng từ lần Audio boot tiếp theo.

Lập trình viên tiếp tục dùng `PushMusic` và `MusicOverride` của Audio cho context hoặc level. Adapter thay lớp nền ở dưới stack: thay scene khi override còn sống không đưa nền lên đỉnh; Dispose override cuối về nền của Current mới. Lập trình viên chọn fade chung tại Audio; adapter không push override và không sở hữu source nhạc riêng.

## Hướng dẫn nhanh

1. Lập trình viên chuẩn bị Audio setup, mixer và Audio boot tại **RiseOn > Audio**.
2. Lập trình viên cấu hình build scenes và boot của Scene tại **RiseOn > Scene**.
3. Lập trình viên tạo bảng tại **RiseOn > Audio > Scene**, thêm scene và kéo Music resource vào từng dòng.
4. Lập trình viên điều hướng bằng SceneSdk; adapter chọn nền theo Current mà không cần caller bổ sung.
5. Lập trình viên dùng **Check MusicOverride** để kiểm cả scene chưa mở, kể cả object inactive; Inspector MusicOverride cũng cảnh báo nếu scene hiện tại có dòng. Lập trình viên giữ cả hai khi muốn override theo lifetime; đây là cảnh báo, không phải lỗi chặn build.

Lập trình viên giữ tên `RiseOnAudioSceneSettings.asset` và đặt asset trực tiếp trong một thư mục Resources khi di chuyển dữ liệu (ví dụ Assets/Audio/Resources/RiseOnAudioSceneSettings.asset); không đặt trong thư mục con như Resources/Audio; Editor báo lỗi nếu asset không còn ở vị trí runtime có thể load. Lập trình viên không tạo nhiều bảng cho cùng project.

## Thành phần

| Người bảo trì đọc | Trách nhiệm |
|---|---|
| [Runtime](Runtime/README.md) | Bảng serialize, validation giá trị và theo dõi Current |
| [Editor](Editor/README.md) | Trang settings, Undo, kiểm build và cảnh báo MusicOverride |
| [Tests](Tests/README.md) | Fixture cô lập và ca nghiệm thu EditMode/PlayMode |

## Lịch sử thay đổi

Người tích hợp đọc [CHANGELOG](CHANGELOG.md) để biết hành vi mới.

## Giấy phép

Người phân phối đọc [MIT](LICENSE.md).