# Лаб. 10: маніфест Aspire для Aspir8 (aspirate generate --aspire-manifest manifest.json).
#
# Aspire 13 описує паролі в URI-рядках підключення (RabbitMQ amqp://, MongoDB mongodb://) окремим ресурсом
# "annotated.string" з filter "uri" ({messaging-password-uri-encoded.value}). aspirate 9.1 цього типу не знає
# і лишає плейсхолдер у ConnectionStrings__messaging / ConnectionStrings__ReviewsDb як є — сервіс не може
# автентифікуватися в RabbitMQ / MongoDB (ACCESS_REFUSED).
# Скрипт підставляє замість такого плейсхолдера посилання на сам параметр ({messaging-password.value}).
# Це коректно, бо параметри-паролі AppHost генеруються без спецсимволів (special: false) — URI-кодування їх не змінює.
#
#   cd Platform.AppHost; ./aspirate-manifest.ps1; aspirate generate --aspire-manifest manifest.json ...; ./aspirate-sanitize.ps1
param([string]$Output = (Join-Path $PSScriptRoot "manifest.json"))

dotnet run --project $PSScriptRoot -- --publisher manifest --output-path $Output | Out-Null
if ($LASTEXITCODE -ne 0) { throw "Aspire manifest publishing failed" }

$utf8 = [Text.UTF8Encoding]::new($false)
$json = [IO.File]::ReadAllText($Output, $utf8)
$manifest = $json | ConvertFrom-Json

$replaced = 0
foreach ($resource in $manifest.resources.PSObject.Properties) {
    if ($resource.Value.type -ne "annotated.string") { continue }
    $placeholder = "{$($resource.Name).value}"
    $json = $json.Replace($placeholder, $resource.Value.value)
    $replaced++
}
# Сам ресурс annotated.string більше ніде не використовується — прибираємо, щоб aspirate не попереджав про невідомий тип
$manifest = $json | ConvertFrom-Json
foreach ($name in @($manifest.resources.PSObject.Properties | ? { $_.Value.type -eq "annotated.string" } | % Name)) {
    $manifest.resources.PSObject.Properties.Remove($name)
}
[IO.File]::WriteAllText($Output, ($manifest | ConvertTo-Json -Depth 100) + "`n", $utf8)
Write-Output "Manifest: $Output (inlined $replaced annotated.string resource(s))"
