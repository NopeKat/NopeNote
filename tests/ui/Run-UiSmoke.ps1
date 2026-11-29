# NopeNote 界面冒烟测试：用临时仓库和 UIA 驱动真实窗口，不改动用户现有数据。
#
# 用法：pwsh -NoProfile -File tests\ui\Run-UiSmoke.ps1 [-ExePath <exe>] [-KeepVault]
# 退出码：0 全部通过；1 有步骤失败。
#
# 运行前会结束正在运行的 NopeNote.Windows，并把
# %LOCALAPPDATA%\NopeNote\settings.json 备份、改指临时仓库，结束时还原。

param(
    [string]$ExePath = '',
    [switch]$KeepVault
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
if ([string]::IsNullOrWhiteSpace($ExePath)) {
    $ExePath = Join-Path $repoRoot 'apps\windows\bin\x64\Debug-Unpackaged\net10.0-windows10.0.26100.0\win-x64\NopeNote.Windows.exe'
}

if (-not (Test-Path -LiteralPath $ExePath)) {
    throw "找不到应用：$ExePath"
}

$settingsDir = Join-Path $env:LOCALAPPDATA 'NopeNote'
$settingsPath = Join-Path $settingsDir 'settings.json'
# 备份就放在设置文件旁边：脚本中途被杀也能在下一次运行前找回现场。
$backupPath = $settingsPath + '.uitest-backup'
$vaultPath = Join-Path $env:TEMP ('nopenote-ui-vault-' + [guid]::NewGuid().ToString('N'))
$script:failures = New-Object System.Collections.Generic.List[string]
$script:process = $null
$script:root = [System.Windows.Automation.AutomationElement]::RootElement

function Write-Step([string]$name, [scriptblock]$body) {
    try {
        & $body
        Write-Host ("PASS  {0}" -f $name) -ForegroundColor Green
    }
    catch {
        $script:failures.Add(("{0} -> {1}" -f $name, $_.Exception.Message))
        Write-Host ("FAIL  {0} -> {1}" -f $name, $_.Exception.Message) -ForegroundColor Red
    }
}

# 每次现找窗口：页面切换后 WinUI 会重建子树，旧引用会变哑。
# 同一进程下还有不带 XAML 内容的辅助窗口，只认挂载了导航根的那个。
function Get-AppWindow {
    if ($null -eq $script:process) { return $null }
    $processCondition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ProcessIdProperty, $script:process.Id)
    $navCondition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, 'RootNavigation')

    foreach ($candidate in $script:root.FindAll([System.Windows.Automation.TreeScope]::Children, $processCondition)) {
        if ($candidate.Current.ClassName -ne 'WinUIDesktopWin32WindowClass') { continue }
        if ($null -ne $candidate.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $navCondition)) {
            return $candidate
        }
    }

    return $null
}

function Find-Element([string]$automationId, [int]$timeoutSeconds = 10) {
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, $automationId)
    $deadline = (Get-Date).AddSeconds($timeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $window = Get-AppWindow
        if ($null -ne $window) {
            $found = $window.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
            if ($null -ne $found) { return $found }
        }
        Start-Sleep -Milliseconds 200
    }
    throw ("等不到元素 {0}；当前窗口内容：{1}" -f $automationId, (Get-WindowSnapshot))
}

# 失败时要能看出当时窗口里到底是什么，否则只能靠猜。
function Get-WindowSnapshot {
    $window = Get-AppWindow
    if ($null -eq $window) { return '没有窗口' }
    $all = $window.FindAll(
        [System.Windows.Automation.TreeScope]::Descendants,
        [System.Windows.Automation.Condition]::TrueCondition)
    $ids = @($all | ForEach-Object { $_.Current.AutomationId } | Where-Object { $_ } | Select-Object -First 30)
    return ("title={0} count={1} ids={2}" -f $window.Current.Name, $all.Count, ($ids -join ','))
}

function Find-ChildByType($element, $controlType, [int]$timeoutSeconds = 10) {
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty, $controlType)
    $deadline = (Get-Date).AddSeconds($timeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $found = $element.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
        if ($null -ne $found) { return $found }
        Start-Sleep -Milliseconds 200
    }
    throw "元素下找不到 $($controlType.ProgrammaticName)"
}

function Invoke-Element($element) {
    try {
        $element.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
        return
    }
    catch {
        # 导航项不支持 Invoke，改用选择模式。
    }

    try {
        $element.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
        return
    }
    catch {
        throw ("元素 {0} 既点不动也选不了" -f $element.Current.AutomationId)
    }
}

function Set-ElementText($element, [string]$text) {
    $element.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($text)
}

function Wait-Until([scriptblock]$condition, [string]$description, [int]$timeoutSeconds = 10) {
    $deadline = (Get-Date).AddSeconds($timeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        if (& $condition) { return }
        Start-Sleep -Milliseconds 250
    }
    throw "超时：$description"
}

function Get-ListItems($element) {
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::ListItem)
    return $element.FindAll([System.Windows.Automation.TreeScope]::Descendants, $condition)
}

function Clear-TempVault([string]$path) {
    if (-not (Test-Path -LiteralPath $path)) { return }
    Get-ChildItem -LiteralPath $path -Recurse -Force -ErrorAction SilentlyContinue |
        ForEach-Object { $_.Attributes = [System.IO.FileAttributes]::Normal }
    Remove-Item -LiteralPath $path -Recurse -Force -ErrorAction SilentlyContinue
}

try {
    if (Test-Path -LiteralPath $backupPath) {
        throw ("发现上一次运行留下的备份 {0}；请先确认设置并把它还原回 settings.json，再重新运行。" -f $backupPath)
    }

    Get-Process -Name 'NopeNote.Windows' -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Milliseconds 500

    if (Test-Path -LiteralPath $settingsPath) {
        Copy-Item -LiteralPath $settingsPath -Destination $backupPath -Force
    }

    New-Item -ItemType Directory -Path $vaultPath -Force | Out-Null
    New-Item -ItemType Directory -Path $settingsDir -Force | Out-Null
    $settings = [ordered]@{
        SelectedAppTheme    = 0
        VaultPath           = $vaultPath
        LegacyImportDone    = $true
        SelectedAppLanguage = 'zh-Hans'
        AppLockSalt         = ''
        AppLockHash         = ''
        DeviceId            = 'uitest01'
        VerboseLogging      = $false
        WindowWidth         = 0
        WindowHeight        = 0
    } | ConvertTo-Json
    Set-Content -LiteralPath $settingsPath -Value $settings -Encoding utf8NoBOM

    $script:process = Start-Process -FilePath $ExePath -PassThru
    $bodyText = 'ui smoke ' + [guid]::NewGuid().ToString('N').Substring(0, 8)

    Write-Step '主窗口出现' {
        Wait-Until {
            $window = Get-AppWindow
            $null -ne $window -and $window.Current.Name -eq 'NopeNote'
        } '主窗口标题为 NopeNote' 30
    }

    Write-Step 'Notes 页加载完成' {
        [void](Find-Element 'NewNoteButton' 20)
        [void](Find-Element 'NotesCommandBar')
        [void](Find-Element 'EmptyStateTextBlock')
    }

    Write-Step '新建笔记并在编辑器输入正文' {
        Invoke-Element (Find-Element 'NewNoteButton')
        Wait-Until {
            try { (Find-Element 'NoteEditor' 1).Current.IsEnabled } catch { $false }
        } '编辑器变为可用' 20
        Set-ElementText (Find-Element 'NoteEditor') $bodyText
    }

    Write-Step '正文确实写进临时仓库' {
        Wait-Until {
            $notesDir = Join-Path $vaultPath '.vault\notes'
            $hit = Get-ChildItem -LiteralPath $notesDir -Filter '*.md' -ErrorAction SilentlyContinue |
                Where-Object {
                    (Get-Content -LiteralPath $_.FullName -Raw -ErrorAction SilentlyContinue) -like ('*' + $bodyText + '*')
                }
            $null -ne $hit
        } '临时仓库里出现含该正文的笔记' 20
    }

    Write-Step '笔记出现在列表中' {
        Wait-Until {
            $items = Get-ListItems (Find-Element 'NotesItemsView' 2)
            @($items | Where-Object { $_.Current.Name -like ('*' + $bodyText + '*') }).Count -gt 0
        } '列表里出现新笔记' 15
    }

    Write-Step '搜索页可用并搜到该笔记' {
        Invoke-Element (Find-Element 'SearchNavItem')
        [void](Find-Element 'SearchPageHeader' 15)
        $searchBox = Find-Element 'SearchInput' 15
        $innerEdit = Find-ChildByType $searchBox ([System.Windows.Automation.ControlType]::Edit) 10
        Set-ElementText $innerEdit $bodyText
        Wait-Until {
            $results = Find-Element 'ResultsList' 2
            $items = Get-ListItems $results
            @($items | Where-Object { $_.Current.Name -like ('*' + $bodyText + '*') }).Count -gt 0
        } '搜索结果里出现该笔记' 20
    }

    Write-Step '回收站页可用且无选中时按钮禁用' {
        Invoke-Element (Find-Element 'TrashNavItem')
        [void](Find-Element 'TrashPageHeader' 15)
        $restore = Find-Element 'RestoreButton' 15
        $purge = Find-Element 'PurgeButton' 15
        if ($restore.Current.IsEnabled) { throw '没有选中项时 Restore 仍可用' }
        if ($purge.Current.IsEnabled) { throw '没有选中项时 Purge 仍可用' }
    }

    Write-Step '设置页可用且关键控件存在' {
        Invoke-Element (Find-Element 'SettingsNavItem')
        [void](Find-Element 'SettingsHeader' 15)
        [void](Find-Element 'themeModeComboBox')
        [void](Find-Element 'languageModeComboBox')
        [void](Find-Element 'GitToggle')
    }

    Write-Step '回到 Notes 页仍然正常' {
        Invoke-Element (Find-Element 'NotesNavItem')
        [void](Find-Element 'NotesCommandBar' 15)
        [void](Find-Element 'NotesItemsView')
    }

    Write-Step '关闭窗口后进程退出' {
        $window = Get-AppWindow
        $window.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close()
        Wait-Until { $script:process.HasExited } '进程退出' 15
    }
}
finally {
    if ($null -ne $script:process -and -not $script:process.HasExited) {
        $script:process.Kill($true)
        $script:process.WaitForExit(5000) | Out-Null
    }

    Get-Process -Name 'NopeNote.Windows' -ErrorAction SilentlyContinue | Stop-Process -Force

    if (Test-Path -LiteralPath $backupPath) {
        Copy-Item -LiteralPath $backupPath -Destination $settingsPath -Force
        Remove-Item -LiteralPath $backupPath -Force
        $restored = Get-Content -LiteralPath $settingsPath -Raw | ConvertFrom-Json
        Write-Host ("设置已还原，仓库指向 {0}" -f $restored.VaultPath)
    }
    elseif (Test-Path -LiteralPath $settingsPath) {
        Remove-Item -LiteralPath $settingsPath -Force
    }

    if ($KeepVault) {
        Write-Host ("临时仓库保留在 {0}" -f $vaultPath)
    }
    else {
        Clear-TempVault $vaultPath
    }
}

if ($script:failures.Count -gt 0) {
    Write-Host ''
    Write-Host ("{0} 个步骤失败：" -f $script:failures.Count) -ForegroundColor Red
    $script:failures | ForEach-Object { Write-Host ("  - {0}" -f $_) }
    exit 1
}

Write-Host ''
Write-Host '界面冒烟全部通过' -ForegroundColor Green
exit 0
