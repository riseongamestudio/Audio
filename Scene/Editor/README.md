# Editor Audio Scene

Lập trình viên chỉnh bảng tại `Project/RiseOn/Audio/Scene`, nhãn **Scene music**, và tạo asset tại `Assets/RiseOn/Audio.Scene/Resources/RiseOnAudioSceneSettings.asset`. Trang dùng SettingsPage, Section, SectionRows, SettingsTree và picker chung của Utils/Scene/Audio; tạo asset chỉ qua nút rõ ràng.

Lập trình viên dùng Check MusicOverride để đọc các mapped scene bằng preview scene, không đổi scene đang mở. Inspector cảnh báo ngay với MusicOverride trong scene đã có dòng. Build kiểm cấu hình trước và phát warning cho xung đột lifetime; warning không cấm chủ ý override nhạc.

Người bảo trì giữ validation ARC ở Audio: adapter gọi validator đã đăng ký của Audio qua runtime friend assembly; không sao chép schema ARC hoặc sửa resource.

Người bảo trì đối chiếu các biên lỗi:

| Bên đọc / tình huống | Hành vi và cách sửa |
|---|---|
| Settings đọc nhiều bảng | Hiện lỗi; lập trình viên giữ một bảng |
| Runtime Audio Ready nhưng thiếu bảng | ObserveReady báo exception qua Audio; lập trình viên tạo bảng rồi boot lại |
| Bảng có SceneId rỗng/trùng, Music thiếu, Gain sai | Settings hiển thị lỗi, build bị chặn, runtime từ chối bảng; lập trình viên sửa dòng |
| Music ARC sai profile hoặc clip Failed | Dùng validator Audio, không thay resource hoặc sửa ARC ngầm |
| Scene thiếu/disabled trong build list hiệu lực | Settings báo lỗi, build bị chặn; lập trình viên sửa SceneId hoặc build scenes |
| Asset sai tên, ngoài Resources hoặc trong thư mục con của Resources | Settings báo lỗi, build bị chặn; lập trình viên đưa bảng về đường dẫn runtime |
| Check MusicOverride / preview scene đọc lỗi | Hiển thị lỗi; preview scene đã mở luôn được đóng trong finally |
| MusicOverride nằm trong mapped scene | Warning, không chặn build; lập trình viên chọn giữ lifetime override hoặc bỏ một cấu hình |
| Runtime resource bị mất sau validation | Audio báo lỗi, adapter không tự chuyển sang default che lỗi |

Người bảo trì giữ Resources key đúng RiseOnAudioSceneSettings: bảng phải là con trực tiếp của một thư mục Resources. Validator dùng cùng key với runtime và chặn build khi bảng nằm trong Resources/Audio.

Người dùng Preview rời trang Scene sẽ dừng đúng session do trang tạo, cả Edit và Play mode. Trang bind AudioPreviewOwner quanh các drawer; deactivate/reload/quit dọn owner đó mà không dừng preview cửa sổ khác hoặc stack của game.