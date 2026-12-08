# Công cụ kiểm Unity

Người bảo trì truyền `--hiddendesk <UPM>/tools/hiddendesk/hiddendesk.ps1` cho `test-scene-module.py` từ checkout/bundle tooling có `riseon.unity_process` và `UnityLifetime.cs`. Mọi phase, kể cả createProject và headless, dùng cùng helper để quản lý desktop ẩn, lifetime và canonical logs, giữ Licensing Client dùng chung.

Receipt đầy đủ ở `<output>-reports/unity-invocations/<id>/process.json`, bản tra cứu ở `<log>.process.json`; lỗi UPM/IPC trả 126, timeout trả 124 và làm phase thất bại. Người phát hành cập nhật pin public sau khi tooling được phát hành; không pin commit local chưa push.
