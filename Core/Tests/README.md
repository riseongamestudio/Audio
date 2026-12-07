# Kiểm package

Người bảo trì chạy tests trong project thử riêng, cài Odin và package file: Core; manifest testables cần `com.riseon.audio` và `com.riseon.bootstrapper`. Người bảo trì chạy Unity batchmode `-executeMethod RiseOn.Audio.Tests.AudioTestSetup.Prepare` (không `-quit`) trong project thử mới trước khi chạy; công cụ từ chối ghi đè authoring không có marker fixture; tests integration dùng catalog Click/Home, clip Tone, ARC Manual/Playlist và RenameCaller trong Assets/AudioVerification, không chạy trên game đang phát triển.

Người bảo trì chạy Unity batchmode với `-runTests -testPlatform EditMode` hoặc `PlayMode -testFilter RiseOn.Audio.Tests -testResults <path> -logFile <path>`. PlayMode dùng BootTestSetup của Bootstrapper để tránh khởi động app thật. Fixture tự tạo listener riêng cho test; runtime Audio không tạo listener.

Người bảo trì giữ regression build gate bỏ qua prefab Sprite lỗi nhưng từ chối resource Audio thiếu, ARC level kế thừa defaults Loop, nullable field/drawer trong Inspector Unity thường, cleanup preview Edit/Play và recursive fold của settings.

Người bảo trì dùng .NET SDK 8.0.408 và `Core/tools~/build-generator.ps1 -Check` để rebuild có lock files, kiểm hash DLL và các kiểm tra analyzer/code generation. Workflow audio-generator chạy cùng lệnh; không cần mở Unity hoặc tải secret.

Người kiểm không coi test managed hoặc compile player là bằng chứng nghe được trên Android/iOS, interruption native hoặc benchmark CPU/GC. Người kiểm cần nghe clip/ARC, pause/resume theo OS và chụp Unity Audio Profiler trên thiết bị đích khi tích hợp game.

Người bảo trì dùng registry Serializables 3.0.0, Utils 5.1.3, Pause 1.0.2 và Bootstrapper 3.0.1 khi kiểm bản này; không cần sửa pack phụ thuộc. Người kiểm consumer có Audio.Scene tạo bảng scene music rỗng trong Project Settings > RiseOn > Audio > Scene trước khi boot Audio.
