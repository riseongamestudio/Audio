# Công cụ Editor

Người bảo trì giữ authoring trong `Assets/RiseOn/Audio/Editor/Audio.asset` để loại dữ liệu nháp và script Editor khỏi Player Resources; runtime settings nằm tại `Assets/RiseOn/Audio/Resources/RiseOnAudioSettings.asset`, code tại `Assets/RiseOn/Audio/Generated/AudioKeys.g.cs`.

Lập trình viên cấu hình âm chung ở Project Settings > RiseOn > Audio. Create setup chỉ sao mixer mẫu và tạo authoring; Enable Audio boot step là thao tác riêng. Apply settings and keys tạo runtime asset và code GUID có thứ tự ổn định; Revert unapplied settings phục hồi authoring đã Apply, không hoàn tác script đã refactor.

Lập trình viên preview rename trước khi tái sinh key. Refactor dùng symbol plan của Utils CodeRename, chụp bytes trước/sau và gộp edits của hai key types; file/authoring đổi thì plan bị từ chối. Editor dùng reflection duy nhất để đọc frozen change plan của Utils 5.1.1 vì API đó chưa cung cấp composition công khai; schema lạ báo lỗi, không đoán regex usages. Runtime không dùng reflection.

Lập trình viên giữ mixer và ARC đúng profile. Validator chỉ đọc SerializedObject của Unity 6000.3 và chặn schema/profile không hỗ trợ. Validator dùng cùng quy tắc options hiệu lực với runtime, kể cả defaults Loop của ARC ngoài catalog. Build chỉ chặn lỗi thuộc dữ liệu Audio; missing component/reference của dữ liệu khác thuộc công cụ kiểm của chủ sở hữu. Build không sửa importer, ARC, mixer hoặc tự Apply. Audit selected assets đọc dữ liệu trong phạm vi chọn, không tự sửa source game.

Lập trình viên preview ngay tại field Sfx/Music của MonoBehaviour/ScriptableObject thường, MusicOverride hoặc owner Odin bằng Preview/Stop; không cần catalog hoặc đổi base class. Options giữ giá trị 0/false và kế thừa defaults khi không bật override. Alt+click các foldout trong settings truyền trạng thái xuống Options và toàn bộ mục con; click thường chỉ đổi foldout được bấm.

Người dùng preview Edit mode sở hữu session tạm, không boot singleton hoặc ghi scene. Preview Play mode giữ riêng handles nên Stop không xóa stack game. Người dùng đóng trang/window, đổi selection, reload/mode hoặc quit để dọn session. Native ARC Inspector vẫn dùng preview gốc của Unity.

Lập trình viên chuyển field key sang resource dùng **RiseOn > Audio > Migration > Preview selected key fields** trên owner đã save trước khi sửa code, đổi cùng serialized path từ SfxKey/MusicKey thành Sfx/Music rồi compile, và bấm **Apply captured key fields**. Công cụ giữ GUID cùng snapshot catalog đã Apply, dùng GlobalObjectId tìm owner và copy resource/options đã resolve; scene phải còn loaded và được developer save sau khi xem Undo. Thiếu owner/GUID, catalog đổi hoặc type/path không khớp sẽ chặn Apply trước khi ghi. Schema picker legacy khác không được đoán theo tên; developer cần chuyển tường minh.


Người dùng runtime preview nhận AlreadyPlaying khi Loop của game đã tồn tại; preview không nhận quyền sở hữu handle đó và Stop/đóng preview không dừng Loop của game.

Người viết adapter Editor tạo một AudioPreviewOwner cho trang, dùng using (owner.Bind()) quanh phần vẽ drawer và gọi owner.Stop() khi deactivate/reload/quit. Bind chỉ gắn owner cho session mới; Stop chỉ nhả đúng sessions còn thuộc owner, không dừng preview thay thế hoặc cửa sổ khác. Owner dùng lại được khi mở trang lần sau.

Người bảo trì dùng AudioPreviewOwner cho chính trang Audio: bind quanh Draw và Stop khi rời trang, không dừng theo cả cửa sổ vì trang khác có thể đã thay preview trong cùng cửa sổ đó.
