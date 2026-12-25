# OtoWake（音分け）

[![PayPal](https://img.shields.io/badge/Donate-PayPal-00457C?style=for-the-badge&logo=paypal&logoColor=white)](https://paypal.me/ServalC4t)

いま聞いている音を、もう1つの出力先（キャプチャボード行きのHDMIなど）にもコピーする小さな常駐ツールです。

- いつもの出力（イヤホンなど）は変えません。音を横から写し取るだけなので、そちらに遅延は足しません。
- ドライバの追加や仮想デバイスは不要です。Windows標準の機能（WASAPIループバック）を使います。
- タスクトレイに常駐します。

*OtoWake mirrors what you hear on the default Windows output to a second output device (for example, HDMI to a capture card), without rerouting or delaying the original. The UI is in Japanese.*

## 使い方

1. `OtoWake.exe` を置き場所を決めて起動します。コピー先を選んで「開始する」を押します。
2. 次回からは画面を出さずに、選んだ出力先へコピーします。
3. タスクトレイのアイコンを右クリックすると、設定できます。

| メニュー | 内容 |
|---|---|
| 設定... | コピー元とコピー先を選びます（どちらも複数可）。アイコンのダブルクリックでも開きます |
| Windows起動時に自動で開始 | サインイン時に起動します（初期状態はオフ） |
| 終了 | ツールを終了します |

自動起動をオンにしたあとでexeを移動した場合は、もう一度オンにし直してください。削除するときは、先に自動起動をオフにして終了し、exeと `%APPDATA%\OtoWake` を消します。

コピー元に「既定の出力デバイス」を選ぶと、Windowsの既定を切り替えても追従します。複数のコピー元を選ぶと、コピー先で混ざって聞こえます。音がループするため、同じデバイスをコピー元とコピー先の両方にはできません。マイクなどの入力デバイスもコピー元にできます（［入力］と表示されます）。そのマイクでWindowsの「このデバイスを聴く」を使っていた場合は、オフにしてください（声が二重になります）。音が来ないときは、Windowsの設定で、デスクトップアプリのマイク使用が許可されているか確認してください。マイクに聞こえるスピーカーをコピー先にすると、ハウリングします。

## 入手

Releasesから、どちらかをダウンロードします。対象は64ビット版のWindows 10／11です。

- **インストーラ**（`OtoWake-x.y.z-setup.exe`）: 現在のユーザー向けに入れ、スタートメニューに登録します。Windowsの設定からアンインストールできます。アンインストールすると設定も消えます。
- **zip**（`OtoWake-x.y.z.zip`）: 好きな場所に解凍して `OtoWake.exe` を起動します。

署名をしていないため、初回にWindowsの警告が出ることがあります。

## ビルド

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

## 制限

- 排他モードで出力しているアプリの音は、コピーできません。
- コピー先は、数十ミリ秒ほど遅れます。配信側で映像とずれる場合は、同期オフセットで合わせてください。
- 2つの機器の時計の差を埋めるため、長時間の動作ではまれに小さな途切れが出る可能性があります（`otowake.log` の droppedPackets と refills で確認できます）。
- コピー先の音量は、コピー先デバイスの音量設定に従います。

## 支援

役に立ったら、開発の支援をご検討ください。

[![PayPal](https://img.shields.io/badge/Donate-PayPal-00457C?style=for-the-badge&logo=paypal&logoColor=white)](https://paypal.me/ServalC4t)

## ファイル（`%APPDATA%\OtoWake` に保存）

- `otowake.settings.txt`: 選んだコピー元とコピー先。消すと次の起動で設定画面が出ます。
- `otowake.log`: 動作の記録。
