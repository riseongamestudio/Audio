# RiseOn Audio

Lập trình viên Unity dùng package này để phát SFX 2D có giới hạn voice, quản lý nhạc theo lifetime và lưu âm lượng theo thiết bị. Lập trình viên game giữ quyền chọn lúc phát, pitch và thời điểm hủy owner.

## Mục lục

- [Yêu cầu](#yêu-cầu)
- [Cài đặt](#cài-đặt)
- [Tổng quan](#tổng-quan)
- [Hướng dẫn nhanh](#hướng-dẫn-nhanh)
- [Scene music](#scene-music)
- [Thành phần](#thành-phần)
- [Lịch sử thay đổi](#lịch-sử-thay-đổi)
- [Giấy phép](#giấy-phép)

## Yêu cầu

| Người cài cần | Phiên bản | Cách có | Dùng cho |
|---|---|---|---|
| Unity | 6000.3 | Unity Hub | API audio và schema ARC Unity 6.3 |
| Odin Inspector | Theo license dự án | Asset Store, cài tay | Gate assembly RiseOn và Inspector options |
| com.riseon.utils | 6.0.0 | Registry RiseOn, package.json | Editor controls và CodeRename |
| com.riseon.utils.pause | 1.0.2 | Registry RiseOn, package.json | Lifetime pause, handler do Audio cung cấp |
| com.riseon.bootstrapper | 4.0.0 | Registry RiseOn, package.json | Đường boot của Audio |
| com.riseon.serializables | 3.0.1 | Registry RiseOn, package.json | EnumMap và SerNullable |
| com.annulusgames.lit-motion | 2.0.2 | OpenUPM, package.json | Fade theo delta unscaled |
| com.unity.modules.audio | 1.0.0 | Unity, package.json | AudioSource, AudioListener và mixer |
| com.riseon.scene, tùy chọn | >=3.0.0 <4.0.0 | Registry RiseOn, cài riêng | Module chọn nhạc nền theo Current; không có hàng cấu hình thì không hoạt động |
| com.riseon.debug, tùy chọn | >=3.0.0 <4.0.0 | Registry RiseOn, cài riêng | Lệnh trong nhóm Audio ở Editor hoặc DEBUG_TOOLS |

## Cài đặt

Lập trình viên cài package từ registry bằng khai báo version dưới đây.

<!-- riseon:self-install -->
```json
{"scopedRegistries":[{"name":"RiseOn","url":"https://upm.riseongamestudio.com","scopes":["com.riseon"]}],"dependencies":{"com.riseon.audio":"4.0.0"}}
```
<!-- /riseon:self-install -->

Lập trình viên thêm scoped registry vào `Packages/manifest.json`:

```json
{"name":"RiseOn","url":"https://upm.riseongamestudio.com","scopes":["com.riseon"]}
```

Lập trình viên thêm OpenUPM cho LitMotion và dependency của nó:

```json
{"name":"OpenUPM","url":"https://package.openupm.com","scopes":["com.annulusgames","com.cysharp"]}
```

Lập trình viên đang phát triển cài `"com.riseon.audio":"file:D:/Unity/Projects/Audio/Core"`; lập trình viên dùng Git cài URL `https://github.com/riseongamestudio/Audio.git?path=/Core`. Các dependency lấy từ registry đã khai trong manifest.

Lập trình viên dùng asmdef thêm reference `RiseOn.Audio`; code khởi tạo nullable options cần reference `RiseOn.Serializables`, còn caller pause cần `RiseOn.Utils.Pause`.

## Tổng quan

Lập trình viên mở **Project Settings > RiseOn > Audio** hoặc **RiseOn/Audio/Settings**. Nút **Create audio setup** tạo authoring, thư mục output và sao chép mixer mẫu vào `Assets/RiseOn/Audio`; mở trang không tạo asset. Lập trình viên dùng nút **Enable Audio boot step** để bật step, rồi **Apply settings and keys** và đợi code biên dịch. Bootstrapper tự khám phá step đã được generator đăng ký; Audio không có step dependency.

Lập trình viên thêm âm chung vào catalog. Mỗi entry giữ GUID bất biến khi đổi tên hoặc sắp xếp, sinh `SfxKeys.Click` và `MusicKeys.Home` trong namespace đã chọn. **Preview renames** dùng symbol đã biên dịch của lần Apply trước. **Refactor usages and apply settings** chỉ ghi các file trong preview còn nguyên nội dung; hỗ trợ SFX và Music cùng file. **Apply settings and keys** riêng cảnh báo usages chưa refactor. **Revert unapplied settings** phục hồi snapshot đã Apply, không hoàn tác script. Lập trình viên rời trang có thay đổi sẽ chọn **Apply settings and keys** hoặc **Discard unapplied settings**; reload script giữ thay đổi chờ Apply. Lập trình viên dùng Revert để khôi phục snapshot đã Apply; trước lần Apply đầu, Discard giữ cấu hình lúc vào trang. Build/Play chặn output, hash hoặc cấu hình chưa hợp lệ; build không tự sửa.

Lập trình viên giữ cấu trúc mixer **Master > Music/Sfx**; các volume tương ứng phải expose đúng **UserMaster/UserMusic/UserSfx**. Lập trình viên có thể thêm group con, effect và snapshot. Validator chỉ đọc cấu trúc và báo lỗi, không chỉnh mixer. Lập trình viên giữ AudioListener của game; runtime Audio không tạo listener/camera hoặc ghi listener pause/volume.

## Hướng dẫn nhanh

Lập trình viên bảo đảm `AudioSdk.Boot` hoàn tất trước caller hoặc `MusicOverride`. Caller sớm phát lỗi, không queue. Subscriber `ObserveReady` nhận callback ngay nếu đã Ready. Cấu hình auto save mặc định bật: boot nạp key PlayerPrefs `RiseOn.Audio` trước nhạc nền. Lập trình viên tự lưu cần tắt auto save và gọi `AudioSdk.ApplySettings(snapshot)` trước khi boot kết thúc.

Lập trình viên phát resource trực tiếp hoặc catalog key:

```csharp
using RiseOn.Audio;
using Game.Audio;

var result = AudioSdk.PlaySfx(SfxKeys.Click);
// Keep a looping voice's handle for its entire owner lifetime.
var loop = AudioSdk.PlaySfx(loopResource, new SfxOptions { Loop = true });
loop.Handle.Stop();
```

Lập trình viên dùng **Preview/Stop** ngay tại field `Sfx`/`Music` trong Inspector Unity thường (MonoBehaviour, ScriptableObject và `MusicOverride`) hoặc Inspector Odin. **Options** bật từng override; ô không bật kế thừa defaults. Đóng Inspector nhả riêng preview của cửa sổ đó. Trong settings, Alt+click foldout mở/đóng mọi mục con; click thường giữ trạng thái mục con.

Lập trình viên giữ âm riêng của level trong field `Sfx`/`Music` hoặc `EnumMap<TEnum,Sfx>` của Serializables; không cần catalog hoặc SO cho từng âm:

```csharp
[SerializeField] private EnumMap<LevelSfx, Sfx> sounds = new();
public void Play(LevelSfx key) {
    AudioSdk.PlaySfx(sounds[key]);
}
```

Lập trình viên dùng token cancellable cho mọi delay, kết hợp lifetime destroy/disable/context ở game. Delay chỉ giữ yêu cầu, tới hạn mới admission. Hủy token sau admission không dừng voice; dùng handle hoặc `StopSfx(resource/key/Sfx)`. `StopSfx` cũng hủy pending cùng resource.

```csharp
var result = await AudioSdk.PlaySfxDelayed(sound, 0.2f, lifetime.Token);
result.Handle.Stop();
```

Lập trình viên dùng `MusicHandle.Dispose()` để rút đúng lớp, kể cả lớp nằm dưới đỉnh. Lớp push mới nhất còn sống thắng; pop về lớp dưới phát lại từ đầu. `MusicOverride` push khi enable, dispose khi disable/destroy và tạo entry mới mỗi lần enable. Game quyết định thứ tự nhiều override, kể cả additive. Audio giữ hai source nhạc; A→B→C giữa fade giữ source có gain lớn hơn, hòa giữ target mới hơn, rồi tái sử dụng source kia.

```csharp
using (AudioSdk.PushMusic(music)) {
    await PlayThisContext(lifetime.Token);
}
AudioSdk.SetMusicPitch(1.2f);
// Restore pitch when the game mode ends.
AudioSdk.SetMusicPitch(1f);
```

Lập trình viên đặt âm lượng hữu hạn 0..1. Mức 0 là tắt; pack suy ra `source.mute` để im thật. Music và Loop vẫn chạy nhịp ở volume 0, one-shot mới trả `Muted`. Lập trình viên tự nhớ mức trước khi tắt nếu cần bật lại. Slider gọi `SaveSettings()` lúc kết thúc gesture; `SetVolume` chỉ áp tức thì và đánh dấu dirty. Shutdown cũng lưu thay đổi còn dirty. Khi auto save tắt, package không đọc/ghi PlayerPrefs. `ObserveSettings` trả subscription cần dispose, gửi hiện trạng sticky và chỉ báo khi snapshot thực sự đổi.

```csharp
AudioSdk.SetVolume(AudioGroup.Music, 0);
AudioSdk.SaveSettings();
using var subscription = AudioSdk.ObserveSettings(snapshot => SaveGamePreferences(snapshot));
```

Lập trình viên cài Audio dùng duy nhất `RiseOn.Audio.AudioPauseHandler` do package cung cấp và generator Utils.Pause đăng ký; không thêm hiện thực `IAudioPauseHandler` trong game vì PAUSE002 chặn hai owner. Lập trình viên dùng mẫu handle dưới đây, không cần tự đăng ký handler. Lập trình viên dùng Utils.Pause riêng, không cài Audio, mới viết adapter audio của hệ thống mình. Lập trình viên pause bằng seam của Utils Pause, giữ từng handle hết lifetime. Audio không tạo counter pause song song. `Pause()` áp mọi nền tảng; `EditorPause()` dùng cùng cơ chế trong Editor, ngoài Editor trả handle rỗng. Gameplay và audio độc lập. Audio đóng băng playback/fade/delay, vẫn cho Stop/cancel/Dispose và nhận voice mới ở trạng thái chờ.

```csharp
using var pause = RiseOn.Utils.Pause.IAudioPauseHandler.Pause();
await ShowPauseMenu();
```

Lập trình viên chọn ARC **Manual** cho SFX; không override Loop và đặt Loop trong SFX defaults thành false hoặc để trống. Nhạc ARC dùng **Automatic, Loop Infinite**; Shuffle/Random yêu cầu **Offset**, Offset Time=0 và tắt randomization thời gian. Sequential tự phát theo danh sách, trigger timing/Offset không có hiệu lực trong chế độ này theo [Unity ARC reference](https://docs.unity3d.com/6000.3/Documentation/Manual/AudioRandomContainer-UI.html). ARC tự quản playlist/biến thể, Audio không sửa hoặc clone shared asset. Lập trình viên kiểm nghe trên build đích; package không bảo đảm gapless hoặc không lặp giữa nhiều source.

Lập trình viên sửa cảnh báo ghi `AudioListener.pause` theo **PAUSE004** của Utils.Pause. Lập trình viên sửa **AUD001** cho AudioSource Play/PlayOneShot/Pause, volume và UserMaster/UserMusic/UserSfx; callback của adapter IAudioPauseHandler được phép pause nguồn nhưng vẫn phải tuân thủ quyền phát và volume. Lập trình viên build mọi nền tảng dùng cùng API managed; package không chặn desktop/WebGL theo target.

## Scene music

Lập trình viên cài `com.riseon.scene` major 3 rồi mở **Project Settings > RiseOn > Audio > Scene music**, cạnh cấu hình Playback. Mục luôn hiện; thiếu Scene thì bảng mờ, nêu dải version và có **Install** theo controls PackAdapters. Scene sai major hiện cảnh báo ở đầu trang với **Install supported Scene**. Audio không kéo Scene vào project qua package.json và không tạo trang settings riêng cho module.

Lập trình viên thêm scene từ danh sách build và gán `Music` (clip/container cùng options của Audio). Mỗi scene chỉ có một hàng. Bảng rỗng giữ nguyên hành vi Audio; module không tạo observer runtime. Scene `Current` đổi thì module chọn nhạc nền dưới mọi `MusicOverride`/`PushMusic`; scene không có hàng dùng **Default music** hoặc im lặng. Additive không đổi Current nên giữ nhạc; reload cùng ID không khởi động lại bài. Lập trình viên bấm **Check MusicOverride** để tìm override, kể cả object đang inactive.

Lập trình viên chỉnh bảng bằng Undo/Redo và **Apply settings and keys** như các cấu hình Audio khác. Authoring `Audio.asset` và runtime `RiseOnAudioSettings.asset` chứa `data.sceneMusic`; mỗi hàng là `sceneGuid` dạng GUID scene và `music` kiểu Audio. Gỡ/cài lại Scene giữ nguyên cấu hình; không serialize `SceneId` hoặc type thuộc Scene. Khi module không bật, validator bỏ qua các hàng chưa dùng này; cài Scene lại sẽ kiểm GUID/resource/bảng build trước Apply hoặc build. Module runtime dùng asmdef riêng, versionDefines `[2.0.0,3.0.0)` và defineConstraints; callback `AudioSdk.ObserveReady` là điểm cắm của Audio, không rải điều kiện biên dịch vào lõi.

## Thành phần

| Consumer dùng | Hành vi |
|---|---|
| `AudioSdk` | Ba overload key/resource/struct, settings, pitch, sticky subscriptions |
| `PlayResult` | Accepted, AlreadyPlaying, Cooldown, VoiceLimit, PendingLimit, Muted, ResourceFailed; Accepted là nhận lệnh, chưa chứng minh nghe được |
| `SfxHandle` / `MusicHandle` | Session + generation/entry; dispose/stop lặp, default hoặc phiên cũ là no-op; không giữ resource |
| `SfxOptions` | `SerNullable` Gain/Pitch/Loop/Cooldown; lời gọi → field/catalog → defaults; 0/false có nghĩa riêng |
| `MusicOptions` | Gain nullable, null=1; fade tổng, clip luôn loop |
| `AudioSettingsSnapshot` | Schema 1 và ba volume; không chứa stack/pitch/game state |
| `MusicOverride` | Component lifetime của lớp nhạc; không phụ thuộc Scene |
| Editor preview | Session riêng HideAndDontSave ngoài Play; Play mode dùng API/policy thật; đóng window/đổi selection/reload/mode/quit dọn handle của công cụ |
| Debug tùy chọn | Status/counters, Play/Stop resource, push/dispose, volume; đóng panel chỉ nhả handle debug tự tạo |
| `AUD001` | Symbol warning khi code consumer gọi thẳng listener/source hoặc ghi tham số mixer của pack; chỉ miễn danh sách assembly Utils/Audio chính xác; hỗ trợ `#pragma warning disable AUD001` kèm lý do |

Lập trình viên mở **Preview and audit > Debug commands** để xem phiên bản Debug hoặc cài pack khi thiếu; major không hỗ trợ được cảnh báo ở đầu trang Audio. Module không có settings asset riêng.

Lập trình viên đọc [runtime](Runtime/README.md), [Editor](Editor/README.md) và [kiểm thử](Tests/README.md) cho các hợp đồng không suy ra từ từng API. Preset P=6, N=12, cooldown=40 ms và fade=1 s lấy từ game hiện có trong studio; người tích hợp cần đo riêng startup, latency, CPU/GC và voice count trên thiết bị của mình.

Lập trình viên xử lý exception cho unknown key, null resource, profile/input sai hoặc chưa Ready. Resource AudioClip Failed trả `ResourceFailed` cho SFX; nhạc failed báo lỗi, không tự pop sang bài khác. SFX drop/cooldown/mute trả status, không ghi lỗi giả. Pending shutdown/cancel hoàn tất canceled một lần. Callback subscriber lỗi được log rồi tiếp tục giao subscriber khác. Persistence lỗi không bị đổi thành thành công.

Người kiểm audit chọn asset/folder rồi bấm **Audit selected assets**. Build chỉ chặn lỗi dữ liệu/cấu hình Audio trong dependencies của enabled scenes, Resources và preloaded assets, bao gồm Sfx/Music trong prefab/SO và MusicOverride. Dynamic load ngoài tập này cần developer chọn audit; công cụ không suy reachability toàn chương trình. Game phải cancel pending, stop loop và rút MusicHandle trước unload/reuse owner; Audio không unload asset thay game.

## Lịch sử thay đổi

Người nâng cấp đọc [CHANGELOG](CHANGELOG.md).

## Profile khởi động

Dev cấu hình bật/tắt, chặn/nền, predecessor, weight, text, action lỗi và ngưỡng chậm trong **Project Settings > RiseOn > Bootstrapper**, theo từng profile. Pack chỉ khai `CreateDefaults()` và dependency bắt buộc; settings nghiệp vụ vẫn thuộc pack này.

Auto mặc định kích hoạt boot một lần từ scene đầu tiên (scene chưa gán dùng Default). Dev muốn kích hoạt chủ động tắt Auto và gọi `BootSdk.Start(BootProfiles.Gameplay)` sau khi Apply profile keys; hàm trả ngay cùng `BootRun` khi gọi lại cùng profile. Dev `await BootSdk.Completed` để chờ bước chặn hoặc gọi `WhenReady()` trên BootStep tương ứng của pack để đọc kết quả bước. Chờ trước kích hoạt hoặc bước bị tắt báo lỗi rõ; profile khác sau kích hoạt bị từ chối. Dev đọc Snapshot/Report để xem cả bước nền.

## Giấy phép

Người sử dụng đọc [MIT](LICENSE.md).
