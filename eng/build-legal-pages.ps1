# Writes docs/privacy*.html and docs/terms*.html from the app's strings, so both say the same.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
function Convert-Inline([string]$text) {
    $html = [Net.WebUtility]::HtmlEncode($text).Replace('&#39;', "'")
    $html = $html -replace '\*\*(.+?)\*\*', '<b>$1</b>'
    $html -replace '`(.+?)`', '<code dir="ltr">$1</code>'
}
function Convert-Body([string]$text) {
    $open = $false
    foreach ($line in $text -split "`r?`n") {
        $bullet = $line.StartsWith('- ')
        if ($bullet -and -not $open) { '        <ul>' }
        if (-not $bullet -and $open) { '        </ul>' }
        $open = $bullet
        if ($bullet) { "          <li>$(Convert-Inline $line.Substring(2))</li>" } else { "        <p>$(Convert-Inline $line)</p>" }
    }
    if ($open) { '        </ul>' }
}
foreach ($lang in 'en-US', 'ar') {
    $strings = [ordered]@{}
    $file = [xml][IO.File]::ReadAllText("$root/src/ApkShell.App/Strings/$lang/Resources.resw")
    foreach ($data in $file.root.data) { $strings[$data.name] = $data.value }
    $arabic = $lang -eq 'ar'
    $suffix = $arabic ? '-ar' : ''
    $otherSuffix = $arabic ? '' : '-ar'
    foreach ($name in 'Privacy', 'Terms') {
        $page = $name.ToLowerInvariant()
        $next = $name -eq 'Privacy' ? 'Terms' : 'Privacy'
        $title = $strings["${name}Title"]
        $homePage = $arabic ? 'ar.html' : 'index.html'
        $otherLink = "<a href=`"$page$otherSuffix.html`" lang=`"$($arabic ? 'en' : 'ar')`">$($arabic ? 'English' : 'العربية')</a>"
        $nextLink = "<a href=`"$($next.ToLowerInvariant())$suffix.html`">$($strings["${next}Title"])</a>"
        $body = foreach ($key in @($strings.Keys) -cmatch "^$name\w+Title$") {
            '      <section class="card">'
            "        <h2>$(Convert-Inline $strings[$key])</h2>"
            Convert-Body $strings[$key -replace 'Title$', 'Text']
            '      </section>'
        }
        $html = @"
<!DOCTYPE html>
<html lang="$($arabic ? 'ar' : 'en')" dir="$($arabic ? 'rtl' : 'ltr')">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <title>$title - ApkShell</title>
  <meta name="description" content="$(Convert-Inline $strings["${name}Subtitle"])">
  <link rel="icon" type="image/png" href="assets/favicon-32.png">
  <link rel="alternate" hreflang="$($arabic ? 'en' : 'ar')" href="$page$otherSuffix.html">
  <link rel="stylesheet" href="assets/site.css">
</head>
<body dir="$($arabic ? 'rtl' : 'ltr')">
  <header class="top">
    <div class="wrap">
      <a class="brand" href="$homePage"><img src="assets/icon-256.png" alt=""><span dir="ltr">ApkShell</span></a>
      <nav class="links always">
        $nextLink
        $otherLink
      </nav>
    </div>
  </header>

  <main class="legal wrap">
    <h1>$title</h1>
    <p class="lead">$(Convert-Inline $strings["${name}Subtitle"])</p>
    <p class="updated">$(Convert-Inline $strings['LegalUpdated'])</p>
    <div class="stack">
$($body -join "`n")
    </div>
    <p><a href="https://github.com/hamzamg/apkshell/issues">$($strings['LegalAsk'])</a> · $nextLink</p>
  </main>
</body>
</html>
"@
        [IO.File]::WriteAllText("$root/docs/$page$suffix.html", $html.Replace("`r`n", "`n") + "`n")
    }
}
