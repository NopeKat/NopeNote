# NopeNote 界面冒烟测试：用临时仓库和 UIA 驱动真实窗口，不改动用户现有数据。
#
# 用法：pwsh -NoProfile -File tests\ui\Run-UiSmoke.ps1 [-ExePath <exe>] [-KeepVault]
# 退出码：0 全部通过；1 有步骤失败。
#
# 脚本用 --settings 让应用读写临时设置文件，真实设置
# %LOCALAPPDATA%\NopeNote\settings.json 不参与，也不会被改写。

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

$realSettingsPath = Join-Path $env:LOCALAPPDATA 'NopeNote\settings.json'
$workRoot = Join-Path $env:TEMP ('nopenote-ui-run-' + [guid]::NewGuid().ToString('N'))
$settingsPath = Join-Path $workRoot 'settings.json'
$vaultPath = Join-Path $workRoot 'vault'
$script:realSettingsHash = if (Test-Path -LiteralPath $realSettingsPath) {
    (Get-FileHash -LiteralPath $realSettingsPath -Algorithm SHA256).Hash
} else { '' }
$script:failures = New-Object System.Collections.Generic.List[string]
$script:keepArtifacts = $false
$script:process = $null
$script:root = [System.Windows.Automation.AutomationElement]::RootElement

function Write-Step([string]$name, [scriptblock]$body) {
    try {
        & $body
        Write-Host ("PASS  {0}" -f $name) -ForegroundColor Green
    }
    catch {
        $detail = $_.Exception.Message
        try {
            $detail = '{0} [{1}]' -f $detail, (Get-WindowSnapshot)
        }
        catch {
            # 诊断信息只是附属，取不到也不能盖住原始失败。
        }

        $script:failures.Add(("{0} -> {1}" -f $name, $detail))
        Save-FailureArtifacts $name
        Write-Host ("FAIL  {0} -> {1}" -f $name, $detail) -ForegroundColor Red
    }
}

# 失败时把窗口截图和诊断文本留在临时目录，脚本收尾时也会保留该目录。
# 只凭一行报错很难分辨是脚本等错了地方还是窗口真的空了。
function Save-FailureArtifacts([string]$name) {
    try {
        $safeName = $name -replace '[^\w\u4e00-\u9fa5-]', '_'
        $textPath = Join-Path $workRoot ('fail-' + $safeName + '.txt')
        Set-Content -LiteralPath $textPath -Value (Get-WindowSnapshot) -Encoding utf8NoBOM
        $script:keepArtifacts = $true

        $window = Get-AppWindow
        if ($null -eq $window) {
            $processCondition = New-Object System.Windows.Automation.PropertyCondition(
                [System.Windows.Automation.AutomationElement]::ProcessIdProperty, $script:process.Id)
            $window = $script:root.FindFirst(
                [System.Windows.Automation.TreeScope]::Children, $processCondition)
        }

        if ($null -eq $window) { return }
        $rect = $window.Current.BoundingRectangle
        if ($rect.Width -le 0 -or $rect.Height -le 0) { return }

        Add-Type -AssemblyName System.Drawing
        $bitmap = New-Object System.Drawing.Bitmap([int]$rect.Width, [int]$rect.Height)
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        $graphics.CopyFromScreen([int]$rect.X, [int]$rect.Y, 0, 0, $bitmap.Size)
        $bitmap.Save((Join-Path $workRoot ('fail-' + $safeName + '.png')),
            [System.Drawing.Imaging.ImageFormat]::Png)
        $graphics.Dispose()
        $bitmap.Dispose()
    }
    catch {
        # 截图失败不影响判定结果。
    }
}

# 每次现找窗口：页面切换后 WinUI 会重建子树，旧引用会变哑。
# 同一进程下还有不带 XAML 内容的辅助窗口，优先认挂载了导航根的那个；
# 都挂不上时退回主窗口本身，让调用方还能试着把它拉回前台。
function Get-AppWindow {
    if ($null -eq $script:process) { return $null }
    $processCondition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ProcessIdProperty, $script:process.Id)
    $navCondition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, 'RootNavigation')

    $fallback = $null
    foreach ($candidate in $script:root.FindAll([System.Windows.Automation.TreeScope]::Children, $processCondition)) {
        if ($candidate.Current.ClassName -ne 'WinUIDesktopWin32WindowClass') { continue }
        if ($null -ne $candidate.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $navCondition)) {
            return $candidate
        }

        if ($null -eq $fallback) { $fallback = $candidate }
    }

    return $fallback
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
# 除了元素 id，还带上进程状态、所有顶层窗口和日志尾部：整窗只剩标题栏按钮
# 这种情况，多半要连日志一起看。
function Get-WindowSnapshot {
    $lines = New-Object System.Collections.Generic.List[string]
    if ($null -ne $script:process) {
        $lines.Add(("pid={0} exited={1} exitCode={2}" -f $script:process.Id, $script:process.HasExited,
                $(if ($script:process.HasExited) { $script:process.ExitCode } else { 'n/a' })))
        $processCondition = New-Object System.Windows.Automation.PropertyCondition(
            [System.Windows.Automation.AutomationElement]::ProcessIdProperty, $script:process.Id)
        foreach ($candidate in $script:root.FindAll([System.Windows.Automation.TreeScope]::Children, $processCondition)) {
            $count = $candidate.FindAll(
                [System.Windows.Automation.TreeScope]::Descendants,
                [System.Windows.Automation.Condition]::TrueCondition).Count
            $state = 'n/a'
            try {
                $state = $candidate.GetCurrentPattern(
                    [System.Windows.Automation.WindowPattern]::Pattern).Current.WindowVisualState
            }
            catch {
            }

            $lines.Add(("window name='{0}' class={1} children={2} state={3} offscreen={4}" -f
                    $candidate.Current.Name, $candidate.Current.ClassName, $count, $state,
                    $candidate.Current.IsOffscreen))
        }

        if (-not $script:process.HasExited) {
            $lines.Add(("responding={0} cpu={1}" -f $script:process.Responding, $script:process.CPU))
        }
    }

    $window = Get-AppWindow
    if ($null -ne $window) {
        $all = $window.FindAll(
            [System.Windows.Automation.TreeScope]::Descendants,
            [System.Windows.Automation.Condition]::TrueCondition)
        $ids = @($all | ForEach-Object { $_.Current.AutomationId } | Where-Object { $_ } | Select-Object -First 30)
        $lines.Add(("main count={0} ids={1}" -f $all.Count, ($ids -join ',')))
    }
    else {
        $lines.Add('main 没有窗口')
    }

    $logPath = Join-Path $env:LOCALAPPDATA 'NopeNote\logs\nopenote.log'
    if (Test-Path -LiteralPath $logPath) {
        $tail = Get-Content -LiteralPath $logPath -Tail 6 -ErrorAction SilentlyContinue
        $lines.Add('log: ' + (($tail | ForEach-Object { $_.Trim() }) -join ' | '))
    }

    return ($lines -join ' ;; ')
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
    Get-Process -Name 'NopeNote.Windows' -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Milliseconds 500

    New-Item -ItemType Directory -Path $vaultPath -Force | Out-Null
    New-Item -ItemType Directory -Path $workRoot -Force | Out-Null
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

    $script:process = Start-Process -FilePath $ExePath -ArgumentList @('--settings', $settingsPath) -PassThru
    $bodyText = 'ui smoke ' + [guid]::NewGuid().ToString('N').Substring(0, 8)

    Write-Step '主窗口出现' {
        Wait-Until {
            $window = Get-AppWindow
            if ($null -eq $window -or $window.Current.Name -ne 'NopeNote') { return $false }
            # 标题栏按钮之外还要有真正的页面内容，避免把半建好的窗口当成就绪。
            $window.FindAll(
                [System.Windows.Automation.TreeScope]::Descendants,
                [System.Windows.Automation.Condition]::TrueCondition).Count -gt 8
        } '主窗口标题为 NopeNote 且已渲染页面内容' 30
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
    # 默认失败也收掉进程；排障时设 NN_UI_KEEP_APP=1 可以把失败的窗口留在屏幕上。
    $keepApp = $env:NN_UI_KEEP_APP -eq '1'
    if ($null -ne $script:process -and -not $script:process.HasExited) {
        if ($script:failures.Count -eq 0 -or -not $keepApp) {
            $script:process.Kill($true)
            $script:process.WaitForExit(5000) | Out-Null
        }
        else {
            Write-Host ("失败，应用进程保留 pid={0}" -f $script:process.Id) -ForegroundColor Yellow
        }
    }

    if ($script:failures.Count -eq 0 -or -not $keepApp) {
        Get-Process -Name 'NopeNote.Windows' -ErrorAction SilentlyContinue | Stop-Process -Force
    }

    $nowHash = if (Test-Path -LiteralPath $realSettingsPath) {
        (Get-FileHash -LiteralPath $realSettingsPath -Algorithm SHA256).Hash
    } else { '' }
    if ($nowHash -ne $script:realSettingsHash) {
        Write-Host ("真实设置被改动了：{0}" -f $realSettingsPath) -ForegroundColor Red
        $script:failures.Add('真实设置文件内容发生变化')
    }

    if ($KeepVault -or $script:keepArtifacts) {
        Write-Host ("临时目录保留在 {0}" -f $workRoot)
    }
    else {
        Clear-TempVault $workRoot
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
