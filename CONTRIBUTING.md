# Contributing to MFDConnect

Thank you for contributing. Start from an up-to-date main, create a focused branch, and open a pull request describing the problem, change, limitations and validation. Discuss significant product or architectural changes with maintainers first.

- Preserve the native MFD and Launcher separation, shared telemetry acquisition and per-MFD configuration. The [technical documentation](docs/README.md) and [design guidelines](docs/Doctrine/design-guidelines.md) describe the contracts.
- Add or update regression tests; never hide a regression by relaxing a functional or architectural assertion. Use concrete data and explicitly represent unavailable telemetry.
- Run the Windows x64 build and tests described in the README. State which automated and physical tests were actually executed.
- Update the maintained documentation for affected features and preserve third-party licenses and attributions. Do not commit SDK binaries, personal information, credentials, private paths, raw telemetry logs or unrelated project assets.
- Keep commits scoped, use Conventional Commits where practical, and do not rewrite shared history.

See [Code of Conduct](CODE_OF_CONDUCT.md) and [Security](SECURITY.md).
