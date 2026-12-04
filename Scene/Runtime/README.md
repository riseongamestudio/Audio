# Runtime Audio Scene

Người bảo trì giữ adapter ở assembly `RiseOn.Audio.Scene`, được Audio 1.0.0 cấp InternalsVisibleTo cho SetBackground. Adapter không thêm API công khai cho game.

Người bảo trì dùng ObserveReady để tạo observer trên chính Audio manager; observer chết cùng Audio và được tạo lại khi Audio boot lại. Reset subscription tại SubsystemRegistration hỗ trợ Enter Play Mode tắt domain reload. Bảng được clone sau validation; runtime không đọc authoring đang sửa.

Người bảo trì so sánh Current.Id chỉ khi handle đã loaded; scene đang unload không gây nhảy về default tạm thời. Scene chưa có ID giữ nền mặc định do Audio boot chọn; lần Update sau khi Current nhận ID sẽ đồng bộ. Adapter đọc Current mỗi frame vì dependency chưa có sự kiện đổi Current.