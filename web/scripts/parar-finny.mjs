import { spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const projetoApi = fileURLToPath(new URL('../../api/src/Finny.Api/', import.meta.url));
const pararFinny = String.raw`
$ErrorActionPreference = 'Stop'
$pasta = (Join-Path (Get-Location).Path 'bin') + [IO.Path]::DirectorySeparatorChar
$processos = Get-Process -Name 'Finny.Api' -ErrorAction SilentlyContinue | Where-Object {
    $_.Path -and $_.Path.StartsWith($pasta, [StringComparison]::OrdinalIgnoreCase)
}
foreach ($processo in $processos) {
    if ($processo.HasExited) { continue }
    Stop-Process -InputObject $processo
    if (-not $processo.WaitForExit(5000)) {
        throw "O Finny (PID $($processo.Id)) nao encerrou."
    }
    Write-Output "Finny encerrado (PID $($processo.Id))."
}
exit 0
`;

const resultado = spawnSync('powershell.exe', ['-NoProfile', '-NonInteractive', '-Command', pararFinny], {
  cwd: projetoApi,
  stdio: 'inherit',
});

if (resultado.error) throw resultado.error;
process.exitCode = resultado.status ?? 1;
