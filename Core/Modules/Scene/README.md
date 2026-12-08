# Scene music

Người bảo trì module dùng `AudioSdk.ObserveReady` để gắn vào vòng boot của Audio. Bảng rỗng không tạo component. Khi đã gắn, module chỉ so sánh typed identity của `SceneSdk.Current`; Scene không có change event công khai, còn sự kiện scene native sẽ đổi cả khi additive nên không thể thay Current làm nguồn quyết định.

Người bảo trì giữ dữ liệu tại `AudioConfiguration.sceneMusic`, dùng GUID chuỗi và Music của chính Audio. Editor và Apply/Revert thuộc trang Audio; assembly module không sở hữu asset hay trang riêng. AudioManager giữ lifetime của cấu hình, nên module không clone hoặc hủy một settings asset thứ hai.

Người nâng cấp Scene sang major khác cần cập nhật range hỗ trợ, kiểm ma trận presence/absence và UI Issues trước khi bật lại module. Lập trình viên cấu hình bảng scene music đọc [README Audio](../../README.md#scene-music).
