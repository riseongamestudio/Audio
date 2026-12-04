# Hợp đồng runtime

Lập trình viên game dùng AudioSdk trên main thread sau AudioBootStep. AudioManager giữ tối đa N SFX và hai music sources. Lập trình viên giữ token context cho delay và handle cho loop/nhạc; resource chỉ được giữ khi catalog hoặc lifetime đang cần nó.

Lập trình viên dùng override Gain trong [0,1], Pitch trong (0,3], Cooldown/Delay/Fade hữu hạn không âm. Defaults hiệu lực: gain/pitch=1, loop=false, cooldown=.04 s. Loop được bảo vệ khỏi steal; request Loop trùng resource nhận lại handle hiện có mà không đổi options.

Lập trình viên dùng SetVolume để thay đổi tức thì và SaveSettings ở cuối gesture. Auto save off bắt buộc initial snapshot trước auto music. Đọc Settings/ObserveSettings để tự lưu; không ghi listener/source/mixer của package từ game.

Người kiểm theo dõi counters trong Debug. Bị phá slot từ ngoài là lỗi; runtime không lặng lẽ tạo source thay thế. Editor script reload dọn session và invalidate handles; caller cần khởi động lại phiên Play hoặc boot lại qua Bootstrapper, không hot reload cấu hình.

Người bảo trì giữ dispatcher fade dùng lại qua boot/retry; LitMotion 2.0.2 đăng ký storage đến cuối domain nên tạo dispatcher theo từng attempt sẽ tăng storage không cần thiết. Shutdown hủy tween và reset payload; capacity native của LitMotion không được báo là bộ nhớ AudioResource còn sống.