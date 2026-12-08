# RiseOn Audio

Lập trình viên Unity dùng [Core](Core/README.md) để phát SFX 2D và nhạc theo lifetime qua `com.riseon.audio` 4.0.0. Module Scene music nằm trong cùng package, chỉ biên dịch khi có `com.riseon.scene` major 3; Audio không khai dependency Scene.

Người bảo trì dùng [CONTRIBUTING](CONTRIBUTING.md), `Core/tools~/build-generator.ps1` và [hướng dẫn kiểm](Core/Tests/README.md) để kiểm package/analyzer cùng hai profile có và không có Scene.
