# tests

Unit and integration test projects for the native solution.

| Project | Focus |
| ------- | ----- |
| `MFDConnect.Core.Tests` | Minimal DI composition · dependency matrix (via `.csproj`) · configuration |
| `MFDConnect.UI.Tests` | Shell · Launcher · configuration integration |
| `MFDConnect.Persistence.Tests` | File store · loading / atomic saving · recovery |
| `MFDConnect.Integrations.Tests` | Integrations · Shared references |

Run from `src/`:

```powershell
dotnet test MFDConnect.sln -c Debug
```
