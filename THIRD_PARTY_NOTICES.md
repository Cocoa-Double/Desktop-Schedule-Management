# Third-party notices / 제3자 고지

Neko Schedule 자체는 [MIT License](LICENSE)입니다. 함께 들어 있거나 쓰는 것들의 고지는 아래와 같습니다.
Neko Schedule itself is under the [MIT License](LICENSE). Notices for bundled or used components follow.

## 함께 배포하는 것 / Bundled

| 이름 | 쓰는 곳 | 라이선스 |
|---|---|---|
| [Pretendard](https://github.com/orioncactus/pretendard) 1.3.9 (Regular, SemiBold) | 화면 글꼴 (`Assets/Resources/Fonts`) | SIL Open Font License 1.1 (전문은 아래) |
| [UniTask](https://github.com/Cysharp/UniTask) | 비동기 처리 | MIT (전문은 아래) |
| [QR Code Generator for .NET](https://github.com/manuelbl/QrCodeGenerator) 2.0.7 (Nayuki 의 [QR Code generator library](https://www.nayuki.io/page/qr-code-generator-library) 이식) | 휴대폰 설정 QR | MIT (전문은 아래), 소스 `Assets/Scripts/App/ThirdParty/QrCodeGenerator` |
| CocoaLib (`com.cocoa.lib`, [Cocoa-Double/Library](https://github.com/Cocoa-Double/Library)) | 바탕화면 창·저장·소리·현지화 등 | 이 앱 작성자의 라이브러리 |
| Unity 엔진 런타임 | 실행 파일 | [Unity 약관](https://unity.com/legal) |

## 그림·소리 / Art and sound

- **캐릭터(Neko)**: [PixelLab](https://www.pixellab.ai)으로 만든 픽셀 그림을 이 앱 작성자가 부품으로 나누고 다듬었습니다. PixelLab 이용 약관에 따라 만든 사람이 소유합니다. 원본·작업 스크립트는 `ArtSource/Character/Neko`.
- **효과음**: 모두 코드로 합성했습니다(`ArtSource/Sound/build_sfx.py`, `build_motion_sfx.py`). 녹음·외부 소리 파일은 쓰지 않았습니다.

## 메신저 이름·아이콘 / Messenger names and icons

카카오톡, Slack, Microsoft Teams, Discord, Telegram, LINE, WhatsApp, 카카오워크, NAVER WORKS, 잔디, Claude 등의 이름과 아이콘은 각 회사의 상표이며 권리는 각 회사에 있습니다. 이 앱은 그 회사들과 관계가 없고 후원·보증을 받지 않습니다.
**이 저장소와 배포 파일에는 메신저 로고·아이콘 파일이 들어 있지 않습니다.** 아이콘은 실행 중에 사용자 PC 에 설치된 앱에서 Windows 를 통해 읽어 화면에만 보입니다(파일로 저장하지 않음).

Product names and icons of the messengers above are trademarks of their respective owners. This app is not affiliated with or endorsed by them. No logo or icon files are included in this repository or in release files; icons are read at run time from apps installed on the user's PC and shown on screen only.

---

## Pretendard — SIL Open Font License 1.1

```
Copyright (c) 2021, Kil Hyung-jin (https://github.com/orioncactus/pretendard),
with Reserved Font Name Pretendard.

This Font Software is licensed under the SIL Open Font License, Version 1.1.
This license is copied below, and is also available with a FAQ at:
https://scripts.sil.org/OFL


-----------------------------------------------------------
SIL OPEN FONT LICENSE Version 1.1 - 26 February 2007
-----------------------------------------------------------

PREAMBLE
The goals of the Open Font License (OFL) are to stimulate worldwide
development of collaborative font projects, to support the font creation
efforts of academic and linguistic communities, and to provide a free and
open framework in which fonts may be shared and improved in partnership
with others.

The OFL allows the licensed fonts to be used, studied, modified and
redistributed freely as long as they are not sold by themselves. The
fonts, including any derivative works, can be bundled, embedded, 
redistributed and/or sold with any software provided that any reserved
names are not used by derivative works. The fonts and derivatives,
however, cannot be released under any other type of license. The
requirement for fonts to remain under this license does not apply
to any document created using the fonts or their derivatives.

DEFINITIONS
"Font Software" refers to the set of files released by the Copyright
Holder(s) under this license and clearly marked as such. This may
include source files, build scripts and documentation.

"Reserved Font Name" refers to any names specified as such after the
copyright statement(s).

"Original Version" refers to the collection of Font Software components as
distributed by the Copyright Holder(s).

"Modified Version" refers to any derivative made by adding to, deleting,
or substituting -- in part or in whole -- any of the components of the
Original Version, by changing formats or by porting the Font Software to a
new environment.

"Author" refers to any designer, engineer, programmer, technical
writer or other person who contributed to the Font Software.

PERMISSION & CONDITIONS
Permission is hereby granted, free of charge, to any person obtaining
a copy of the Font Software, to use, study, copy, merge, embed, modify,
redistribute, and sell modified and unmodified copies of the Font
Software, subject to the following conditions:

1) Neither the Font Software nor any of its individual components,
in Original or Modified Versions, may be sold by itself.

2) Original or Modified Versions of the Font Software may be bundled,
redistributed and/or sold with any software, provided that each copy
contains the above copyright notice and this license. These can be
included either as stand-alone text files, human-readable headers or
in the appropriate machine-readable metadata fields within text or
binary files as long as those fields can be easily viewed by the user.

3) No Modified Version of the Font Software may use the Reserved Font
Name(s) unless explicit written permission is granted by the corresponding
Copyright Holder. This restriction only applies to the primary font name as
presented to the users.

4) The name(s) of the Copyright Holder(s) or the Author(s) of the Font
Software shall not be used to promote, endorse or advertise any
Modified Version, except to acknowledge the contribution(s) of the
Copyright Holder(s) and the Author(s) or with their explicit written
permission.

5) The Font Software, modified or unmodified, in part or in whole,
must be distributed entirely under this license, and must not be
distributed under any other license. The requirement for fonts to
remain under this license does not apply to any document created
using the Font Software.

TERMINATION
This license becomes null and void if any of the above conditions are
not met.

DISCLAIMER
THE FONT SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO ANY WARRANTIES OF
MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT
OF COPYRIGHT, PATENT, TRADEMARK, OR OTHER RIGHT. IN NO EVENT SHALL THE
COPYRIGHT HOLDER BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY,
INCLUDING ANY GENERAL, SPECIAL, INDIRECT, INCIDENTAL, OR CONSEQUENTIAL
DAMAGES, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING
FROM, OUT OF THE USE OR INABILITY TO USE THE FONT SOFTWARE OR FROM
OTHER DEALINGS IN THE FONT SOFTWARE.
```

## UniTask — MIT License

```
The MIT License (MIT)

Copyright (c) 2019 Yoshifumi Kawai / Cysharp, Inc.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## QR Code Generator for .NET — MIT License

```
MIT License

Copyright (c) 2018 Manuel Bleichenbacher

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```
