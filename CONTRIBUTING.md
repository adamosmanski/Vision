# Contributing to Vision

Thanks for helping! Bug reports, ideas, translations and pull requests are all welcome. You can write in English or Polish.

## Reporting bugs and ideas

Use the [issue forms](https://github.com/adamosmanski/Vision/issues/new/choose). For a bug, attach the logs: on the computer the log button next to the version in Settings, on the phone *Settings → Share log*. Security problems go to the [private advisory form](https://github.com/adamosmanski/Vision/security/advisories/new), never to a public issue (see [SECURITY.md](SECURITY.md)).

## Branches

| Branch | What it is |
|---|---|
| `main` | Released code. Every release is a tag on `main` (`v4.1.0`). Nobody pushes here directly. |
| `dev` | The next version. All pull requests go here. |
| `feature/<name>`, `fix/<name>` | Your work, created from `dev`, for example `feature/stream-deck-plugin` or `fix/usb-reconnect`. |

The flow is **`feature/…` or `fix/…` → pull request to `dev` → pull request `dev` → `main` for a release**. Branches are deleted after they are merged; the tags keep every released version.

## Building

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) (see `global.json`). The Android app also needs the `maui-android` workload (`dotnet workload install maui-android`).

```powershell
dotnet build src/Vision.Desktop.Windows        # Windows app (WPF)
dotnet build src/Vision.Desktop.Avalonia       # Linux and macOS app
dotnet build src/Vision.Mobile -f net10.0-android
dotnet test tests/Vision.Protocol.Tests
dotnet test tests/Vision.Desktop.Core.Tests
```

More details, including the H.264 decoder, `adb` and release builds, are in the README under [Building from source](README.md#building-from-source). Every pull request is built and tested on Windows, Linux and Android by GitHub Actions.

## Pull requests

- Keep one topic per pull request and describe what changed and how you tested it.
- Follow the existing code style; the build must have no warnings.
- Text shown in the apps lives in `Strings*.resx` (`src/Vision.Desktop.Core/Localization` and `src/Vision.Mobile/Localization`). When you add a text, add it to every language file; if you cannot translate it, copy the English text and say so in the pull request.
- Add a line to `CHANGELOG.md` under the next version for anything users will notice.

## License

Vision is licensed under [GPL-3.0](LICENSE). By sending a pull request you agree that your contribution is licensed under the same terms.
