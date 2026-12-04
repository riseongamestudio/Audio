# Kiểm Audio Scene

Người bảo trì tạo project thử riêng từ PackageSandbox, chỉ giữ Odin và các dependency cần thiết; không chạy fixture trên project game. Người bảo trì dùng manifest với `testables` gồm `com.riseon.audio.scene` và `com.riseon.bootstrapper` để bật BootHarness.

Người bảo trì chạy Unity batchmode `-executeMethod RiseOn.Audio.Scene.Tests.SceneAudioTestSetup.Prepare` một lần trong project thử mới. Fixture tạo scene, tone, runtime Audio settings, bảng adapter và build list; fixture thay dữ liệu nghiệm thu nên chỉ dành cho project thử riêng.

Người bảo trì chạy `-runTests -testPlatform EditMode -testFilter RiseOn.Audio.Scene.Tests` để kiểm bảng, lỗi giá trị, warning inactive và Undo. Người bảo trì chạy cùng filter với `-testPlatform PlayMode` để kiểm Audio boot sau Scene, đổi Current dưới PushMusic, additive load/unload, default và lifetime MusicOverride. PlayMode test dùng Editor serialization để đặt field component và chạy trong Editor.

Người bảo trì compile player scripts Android/iOS riêng bằng PlayerBuildInterface; suite này không thay cho build và nghe audio trên thiết bị.

Người bảo trì kiểm import trên project chưa có Library bằng bản xuất từ Git index để kiểm đúng bytes chuẩn bị commit. EditMode kiểm thêm Resources key trực tiếp/lồng/sai tên/ngoài Resources và build gate. EditMode/PlayMode kiểm deactivate trang trong cùng window, owner dùng lại, preview cửa sổ khác và preview thay thế; PlayMode kiểm cả override của game còn sống.

Người bảo trì lưu ý fixture PlayMode thay render-only frame barrier nội bộ của Scene bằng NextFrame qua reflection trong mã test; native scene loading/unloading vẫn chạy. Fixture nạp scene nguồn và reset quyền sở hữu Scene trước từng ca để TestRunner không nằm trong scene bị unload. Mã runtime adapter không dùng reflection. Suite kiểm cả hai thứ tự boot, default None và reload cùng SceneId; suite không xác minh hiệu ứng render của Scene.