# project-foundation proofs

**HEAD**: c81bf18
**Tree**: clean
**Shell**: /usr/bin/bash -o pipefail
**Result**: 18 pass, 0 fail

| Check | Proof | Result |
| --- | --- | --- |
| FOUND-01 | `run all` | pass |
| FOUND-02 | `run all` | pass |
| FOUND-03 | `run all` | pass |
| FOUND-04 | `run all` | pass |
| FOUND-05 | `run all` | pass |
| FOUND-06 | `run all` | pass |
| FOUND-07 | `run all` | pass |
| FOUND-08 | `run all` | pass |
| FOUND-09 | `run all` | pass |
| FOUND-10 | `run all` | pass |
| FOUND-11 | `run all` | pass |
| FOUND-12 | `run all` | pass |
| FOUND-13 | `run all` | pass |
| FOUND-14 | `run all` | pass |
| FOUND-15 | `run all` | pass |
| Build | `dotnet build OpenModbus.slnx` | pass |
| Build | `dotnet format OpenModbus.slnx --verify-no-changes` | pass |
| Build | `dotnet test --solution OpenModbus.slnx` | pass |

## Output

`Run all` - exit 0

```
aprovado FOUND-02 every compiler warning is a build error(projectName: "OpenModbus.Domain") (0ms)
  de /home/marcosp/projects/open-modbus/tests/OpenModbus.Architecture.Tests/bin/Debug/net10.0/OpenModbus.Architecture.Tests.dll (net10.0|x64)
aprovado FOUND-01 the solution has exactly the four layer projects under src, targeting net10.0 (9ms)
  de /home/marcosp/projects/open-modbus/tests/OpenModbus.Architecture.Tests/bin/Debug/net10.0/OpenModbus.Architecture.Tests.dll (net10.0|x64)
/home/marcosp/projects/open-modbus/tests/OpenModbus.Architecture.Tests/bin/Debug/net10.0/OpenModbus.Architecture.Tests.dll (net10.0|x64) aprovado (5s 846ms)

Resumo da execução de teste: Aprovado!
  /home/marcosp/projects/open-modbus/tests/OpenModbus.Desktop.Tests/bin/Debug/net10.0/OpenModbus.Desktop.Tests.dll (net10.0|x64) aprovado (1s 995ms)
  /home/marcosp/projects/open-modbus/tests/OpenModbus.Architecture.Tests/bin/Debug/net10.0/OpenModbus.Architecture.Tests.dll (net10.0|x64) aprovado (5s 846ms)

  total: 38
  falhou: 0
  concluído com êxito: 38
  ignorados: 0
  duração: 6s 240ms
```
