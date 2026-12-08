# Kiểm package

Người bảo trì chạy tests trong project thử riêng, cài Odin và package file: Core; manifest testables cần `com.riseon.audio` và `com.riseon.bootstrapper`. Người bảo trì chạy Unity batchmode `-executeMethod RiseOn.Audio.Tests.AudioTestSetup.Prepare` (không `-quit`) trong project thử mới trước khi chạy; công cụ từ chối ghi đè authoring không có marker fixture; tests integration dùng catalog Click/Home, clip Tone, ARC Manual/Playlist và RenameCaller trong Assets/AudioVerification, không chạy trên game đang phát triển.

Người bảo trì chạy Unity batchmode với `-runTests -testPlatform EditMode` hoặc `PlayMode -testFilter RiseOn.Audio.Tests -testResults <path> -logFile <path>`. PlayMode dùng BootTestSetup của Bootstrapper để tránh khởi động app thật. Fixture tự tạo listener riêng cho test; runtime Audio không tạo listener.

Người bảo trì giữ regression build gate bỏ qua prefab Sprite lỗi nhưng từ chối resource Audio thiếu, ARC level kế thừa defaults Loop, nullable field/drawer trong Inspector Unity thường, cleanup preview Edit/Play và recursive fold của settings.

Người bảo trì dùng .NET SDK 8.0.408 và `Core/tools~/build-generator.ps1 -Check` để rebuild có lock files, kiểm hash DLL và các kiểm tra analyzer/code generation. Workflow audio-generator chạy cùng lệnh; không cần mở Unity hoặc tải secret.

Người kiểm không coi test managed hoặc compile player là bằng chứng nghe được trên Android/iOS, interruption native hoặc benchmark CPU/GC. Người kiểm cần nghe clip/ARC, pause/resume theo OS và chụp Unity Audio Profiler trên thiết bị đích khi tích hợp game.

Người bảo trì dùng Serializables 3.0.1, Utils 6.0.0, Pause 1.0.2 và Bootstrapper 4.0.0 khi kiểm bản này. Module Debug hỗ trợ major 3; module Scene hỗ trợ major 3. Bảng scene music rỗng không cần asset hay bước setup bổ sung.


## Ma trận Scene tùy chọn

Người bảo trì trên Windows chạy `tools/test-scene-module.py` từ gốc repo trong Python 3.11+, Unity 6000.3.19f1 có module Android/iOS và Odin đã có license. Mỗi profile dùng output mới nằm ngoài checkout:

```powershell
python tools/test-scene-module.py --unity '<Unity.exe>' --odin-source '<Sirenix>' --hiddendesk '<upm>/tools/hiddendesk/hiddendesk.ps1' --output '<temporary>/audio-with-scene' --scene with
python tools/test-scene-module.py --unity '<Unity.exe>' --odin-source '<Sirenix>' --hiddendesk '<upm>/tools/hiddendesk/hiddendesk.ps1' --output '<temporary>/audio-without-scene' --scene without
```

Người kiểm dependency đang phát triển thêm `--local-root <thư mục clone các repo>`; script đọc riseon-pack.json và chép closure dependency sang LocalPackages. Mặc định CI lấy dependency registry đúng version; profile with cài Scene 3.0.0, profile without không cài Scene. Script chép Audio bằng bytes, không chạy trên game hay sửa source dependency. Người kiểm thêm `--extra-source <Data/Core>` hoặc `<Achievement/Core>` để chạy cả test các package đó khi cần; không thêm Cloud.

Người kiểm nhận log/XML/compile JSON tại thư mục `<output>-reports`. Lượt compile xác nhận DLL Audio.Scene có/không trong Editor, Android và iOS, sau đó chạy test lõi EditMode/PlayMode ở cả hai profile. Profile with chuẩn bị fixture scene sau test lõi rồi kiểm mapping, fallback/default None, override, additive, reload và không cấu hình. Core tests kiểm mapping bằng kiểu Audio, giữ resource/Gain=0, serialization, Undo/Redo khi sửa bảng hiện tại và major không hỗ trợ. Test vẽ/PlayMode chạy qua HiddenDesk với `-force-d3d11`; mỗi process có timeout.

Người vận hành CI cung cấp runner nhãn `self-hosted`, `Windows`, `riseon-unity` cùng biến `RISEON_UNITY`, `RISEON_ODIN_SOURCE`, `RISEON_HIDDENDESK`; runner cần license Unity/Odin hợp lệ và module Android/iOS. Workflow `scene-module.yml` chạy ma trận with/without và lưu báo cáo; repo không chứa SDK có license. Reviewer chỉ coi workflow đã khai là cấu hình CI, cần kết quả job thật để kết luận runner đã chạy.


Người kiểm thêm `--debug with` để cài Debug 3.0.1; mặc định `without` không cài Debug. CI kiểm Scene × Debug × Odin. Compile kiểm đúng trạng thái Audio/Data/Achievement.Debug trong Editor; player không có DEBUG_TOOLS thì không chứa module.

Người kiểm thêm Data/Achievement khi có Debug dùng phase **prepare-dependencies** (đã nằm trong lượt all) để tạo/Apply cấu hình Debug thật trong project thử trước Play. Tool không tắt validator của Debug. Người kiểm fault Achievement chạy riêng explicit test theo README Achievement trong process Unity mới.

Người kiểm thêm `--graphics` nếu Unity headless crash lúc thoát: các phase kiểm chạy D3D11 trên HiddenDesk, không đưa cửa sổ lên desktop người dùng. CI có Odin dùng chế độ này; không Odin vẫn kiểm Requirements bằng batchmode không đồ họa. Một exit crash vẫn làm job thất bại, không đổi thành pass vì có report.
