# Лаб. 10: прибрати відкриті секрети з aspirate-output перед комітом.
#
# aspirate кладе значення параметрів AppHost, переданих через WithEnvironment (ключ JWT, паролі SQL / Redis / RabbitMQ,
# похідні *_PASSWORD, *_URI), у configMapGenerator.literals — тобто відкритим текстом у kustomization.yaml.
# Скрипт для кожного ресурсу:
#   1) переносить такі literals у файл .<ресурс>.param.secrets (ігнорується git — див. .gitignore);
#   2) додає secretGenerator <ресурс>-param-secrets і envFrom.secretRef у Deployment / StatefulSet.
# Kubernetes отримує ті самі змінні оточення, але вже з Secret; у репозиторії лишаються лише несекретні налаштування.
#
#   cd Platform.AppHost; aspirate generate ...; ./aspirate-sanitize.ps1; aspirate apply   (або kubectl apply -k ./aspirate-output)
param([string]$OutputPath = (Join-Path $PSScriptRoot "aspirate-output"))

$sensitive = '(?i)(PASSWORD|_PASS$|SECRET|_URI$)'
$utf8 = [Text.UTF8Encoding]::new($false)
$moved = 0

foreach ($kustomization in Get-ChildItem $OutputPath -Recurse -Filter kustomization.yaml) {
    $dir = $kustomization.Directory
    if ($dir.FullName -eq (Resolve-Path $OutputPath).Path) { continue }   # кореневий kustomization — лише перелік ресурсів
    $name = $dir.Name
    $lines = [IO.File]::ReadAllLines($kustomization.FullName, $utf8)

    $keep = New-Object System.Collections.Generic.List[string]
    $secretLines = New-Object System.Collections.Generic.List[string]
    foreach ($line in $lines) {
        $literal = [regex]::Match($line, '^\s*-\s*([^=\s]+)=(.*)$')
        if ($literal.Success -and $literal.Groups[1].Value -match $sensitive) {
            $secretLines.Add("$($literal.Groups[1].Value)=$($literal.Groups[2].Value)")
        } else {
            $keep.Add($line)
        }
    }
    if ($secretLines.Count -eq 0) { continue }

    $secretFile = Join-Path $dir.FullName ".$name.param.secrets"
    [IO.File]::WriteAllLines($secretFile, $secretLines, $utf8)

    $text = ($keep -join "`n").TrimEnd()
    if ($text -notmatch "$name-param-secrets") {
        if ($text -match '(?m)^secretGenerator:') {
            $text = $text -replace '(?m)^secretGenerator:', "secretGenerator:`n- name: $name-param-secrets`n  envs:`n  - .$name.param.secrets"
        } else {
            $text += "`n`nsecretGenerator:`n- name: $name-param-secrets`n  envs:`n  - .$name.param.secrets"
        }
    }
    [IO.File]::WriteAllText($kustomization.FullName, $text + "`n", $utf8)

    # envFrom.secretRef на новий Secret у робочому навантаженні ресурсу
    foreach ($workload in Get-ChildItem $dir.FullName -Include deployment.yaml, statefulset.yaml -File -Recurse) {
        $yaml = [IO.File]::ReadAllText($workload.FullName, $utf8)
        if ($yaml -match "$name-param-secrets") { continue }
        # Відступи різні: Deployment — 8 пробілів, StatefulSet — 10; елемент списку може мати додатковий відступ
        $envFrom = [regex]::Match($yaml, '(?m)^(?<ind>[ ]+)envFrom:[ \t]*\r?\n(?<item>[ ]+)- ')
        if ($envFrom.Success) {
            $item = $envFrom.Groups['item'].Value
            $ref = "$item- secretRef:`n$item    name: $name-param-secrets`n"
            $yaml = $yaml.Insert($envFrom.Index + $envFrom.Length - $item.Length - 2, $ref)
        } else {
            $image = [regex]::Match($yaml, '(?m)^(?<ind>[ ]+)image: .*$')
            $ind = $image.Groups['ind'].Value
            $yaml = $yaml.Insert($image.Index + $image.Length, "`n${ind}envFrom:`n$ind- secretRef:`n$ind    name: $name-param-secrets")
        }
        [IO.File]::WriteAllText($workload.FullName, $yaml, $utf8)
    }
    $moved += $secretLines.Count
    Write-Output ("{0,-20} {1} key(s) -> .{0}.param.secrets" -f $name, $secretLines.Count)
}
Write-Output "Moved $moved sensitive value(s) out of ConfigMaps"

# Aspire додає кожному проєкту endpoint "https" з тим самим targetPort, що й "http" / "grpc" (у кластері TLS немає).
# У Deployment це дає два записи з однаковим containerPort — Kubernetes відхиляє такий маніфест (duplicate entries).
# Лишаємо перший запис кожного порту.
$deduped = 0
foreach ($deployment in Get-ChildItem $OutputPath -Recurse -Filter deployment.yaml) {
    $lines = [IO.File]::ReadAllLines($deployment.FullName, $utf8)
    $out = New-Object System.Collections.Generic.List[string]
    $seen = @{}
    for ($i = 0; $i -lt $lines.Length; $i++) {
        $nameLine = [regex]::Match($lines[$i], '^(\s*)- name: (\S+)\s*$')
        $portLine = if ($i + 1 -lt $lines.Length) { [regex]::Match($lines[$i + 1], '^\s*containerPort: (\d+)\s*$') } else { $null }
        if ($nameLine.Success -and $portLine -and $portLine.Success) {
            $port = $portLine.Groups[1].Value
            if ($seen.ContainsKey($port)) { $i++; $deduped++; continue }   # пропускаємо "- name" і "containerPort"
            $seen[$port] = $true
        }
        $out.Add($lines[$i])
    }
    [IO.File]::WriteAllLines($deployment.FullName, $out, $utf8)
}
# Те саме в Service: "https" дублює port / targetPort іншого endpoint-а
foreach ($service in Get-ChildItem $OutputPath -Recurse -Filter service.yaml) {
    $lines = [IO.File]::ReadAllLines($service.FullName, $utf8)
    $out = New-Object System.Collections.Generic.List[string]
    $seen = @{}
    for ($i = 0; $i -lt $lines.Length; $i++) {
        $nameLine = [regex]::Match($lines[$i], '^\s*- name: (\S+)\s*$')
        $portLine = if ($i + 1 -lt $lines.Length) { [regex]::Match($lines[$i + 1], '^\s*port: (\d+)\s*$') } else { $null }
        if ($nameLine.Success -and $portLine -and $portLine.Success) {
            $port = $portLine.Groups[1].Value
            if ($seen.ContainsKey($port)) { $i += 2; $deduped++; continue }   # "- name", "port", "targetPort"
            $seen[$port] = $true
        }
        $out.Add($lines[$i])
    }
    [IO.File]::WriteAllLines($service.FullName, $out, $utf8)
}
Write-Output "Removed $deduped duplicate port entr(y/ies)"
