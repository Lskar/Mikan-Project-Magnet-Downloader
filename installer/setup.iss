; 蜜柑磁链助手 (Mikan Magnet Studio) Inno Setup 6 安装包脚本

#define MyAppName "蜜柑磁链助手"
#define MyAppEngName "Mikan Magnet Studio"
#define MyAppVersion "2.2.0"
#define MyAppPublisher "Mikan Magnet Studio"
#define MyAppExeName "蜜柑磁链助手.exe"

[Setup]
AppId={{9F7C2B61-4B2E-4D1B-9A1C-8E5D3F4A2B10}}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\release
OutputBaseFilename=蜜柑磁链助手-Setup-{#MyAppVersion}
SetupIconFile=..\desktop\Assets\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
DisableProgramGroupPage=yes
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "chinesesimp"; MessagesFile: "compiler:Default.isl"

[Messages]
SetupAppTitle=安装向导
SetupWindowTitle=安装 - %1
UninstallAppTitle=卸载
UninstallAppFullTitle=%1 卸载程序
InformationTitle=提示
ConfirmTitle=确认
ErrorTitle=错误
SetupLdrStartupMessage=即将安装 %1，是否继续？
ExitSetupTitle=退出安装
ExitSetupMessage=安装尚未完成。如果现在退出，程序将不会被安装。%n%n您可以稍后再次运行安装程序以完成安装。%n%n确定要退出安装吗？
SetupAppRunningError=检测到 %1 正在运行。%n%n请先关闭正在运行的程序窗口，然后点击“确定”继续，或点击“取消”退出。
UninstallAppRunningError=检测到 %1 正在运行。%n%n请先关闭正在运行的程序窗口，然后点击“确定”继续，或点击“取消”退出。
PrivilegesRequiredOverrideTitle=选择安装模式
PrivilegesRequiredOverrideInstruction=请选择安装方式
PrivilegesRequiredOverrideText1=%1 可以为电脑的所有用户安装（需要管理员权限），或仅为您当前用户安装。
PrivilegesRequiredOverrideText2=%1 可以仅为您当前用户安装，或为电脑的所有用户安装（需要管理员权限）。
PrivilegesRequiredOverrideAllUsers=为所有用户安装(&A)
PrivilegesRequiredOverrideAllUsersRecommended=为所有用户安装(&A)（推荐）
PrivilegesRequiredOverrideCurrentUser=仅为我安装(&M)
PrivilegesRequiredOverrideCurrentUserRecommended=仅为我安装(&M)（推荐）
ButtonBack=< 上一步(&B)
ButtonNext=下一步(&N) >
ButtonInstall=立即安装(&I)
ButtonOK=确定
ButtonCancel=取消
ButtonYes=是(&Y)
ButtonYesToAll=全部是(&A)
ButtonNo=否(&N)
ButtonNoToAll=全部否(&O)
ButtonFinish=完成(&F)
ButtonBrowse=浏览(&B)...
ButtonWizardBrowse=浏览(&R)...
ButtonNewFolder=新建文件夹(&M)
ClickNext=点击“下一步”继续，或点击“取消”退出安装。
BrowseDialogTitle=选择文件夹
BrowseDialogLabel=请在下方列表中选择一个文件夹，然后点击“确定”。
NewFolderName=新建文件夹
WelcomeLabel1=欢迎使用 [name] 安装向导
WelcomeLabel2=即将在您的计算机上安装 [name/ver]。%n%n本安装包已内置运行所需的全部组件，安装完成后即可直接打开使用。%n%n建议您在继续前关闭其他正在运行的应用程序。
WizardSelectDir=选择安装位置
SelectDirDesc=您希望将 [name] 安装到哪个文件夹？
SelectDirLabel3=安装程序将把 [name] 安装到以下文件夹中。
SelectDirBrowseLabel=点击“下一步”继续。如果您希望安装到其他路径，请点击“浏览”。
DiskSpaceGBLabel=至少需要 [gb] GB 可用磁盘空间。
DiskSpaceMBLabel=至少需要 [mb] MB 可用磁盘空间。
DirExistsTitle=文件夹已存在
DirExists=文件夹：%n%n%1%n%n已经存在。是否仍要安装到此文件夹？
DirDoesntExistTitle=文件夹不存在
DirDoesntExist=文件夹：%n%n%1%n%n不存在。是否立即创建该文件夹？
WizardSelectTasks=选择附加任务
SelectTasksDesc=您希望执行哪些附加任务？
SelectTasksLabel2=请选择在安装 [name] 期间希望执行的附加任务，然后点击“下一步”。
WizardReady=准备就绪
ReadyLabel1=安装程序已准备好将 [name] 安装到您的计算机上。
ReadyLabel2a=点击“立即安装”开始安装；如果需要检查或修改设置，请点击“上一步”。
ReadyLabel2b=点击“立即安装”开始安装。
ReadyMemoDir=目标安装位置：
ReadyMemoGroup=开始菜单文件夹：
ReadyMemoTasks=附加任务：
WizardPreparing=正在准备安装
PreparingDesc=正在准备将 [name] 安装到您的计算机上。
ApplicationsFound=以下程序正在使用安装需要更新的文件，建议允许安装程序自动关闭它们。
CloseApplications=自动关闭相关程序(&A)
DontCloseApplications=不要关闭这些程序(&D)
WizardInstalling=正在安装
InstallingLabel=正在将 [name] 安装到您的计算机上，请稍候...
FinishedHeadingLabel=[name] 安装完成
FinishedLabelNoIcons=已在您的计算机上完成 [name] 的安装。
FinishedLabel=已在您的计算机上完成 [name] 的安装。您可以通过桌面或开始菜单快捷方式启动软件。
ClickFinish=点击“完成”退出安装向导。
RunEntryExec=立即启动 %1
StatusClosingApplications=正在关闭相关程序...
StatusCreateDirs=正在创建目录...
StatusExtractFiles=正在释放文件...
StatusCreateIcons=正在创建快捷方式...
StatusCreateRegistryEntries=正在写入安装信息...
StatusSavingUninstall=正在保存卸载信息...
StatusRunProgram=正在完成安装...
StatusRollback=正在回滚更改...
ConfirmUninstall=您确定要彻底卸载 %1 及其所有组件吗？
UninstallStatusLabel=正在从您的计算机中移除 %1，请稍候...
UninstalledAll=已成功将 %1 从您的计算机中移除。
UninstalledMost=%1 卸载完成，部分残留文件可按需手动清理。
WizardUninstalling=正在卸载
StatusUninstalling=正在卸载 %1...

[CustomMessages]
chinesesimp.CreateDesktopIcon=创建桌面快捷方式(&D)
chinesesimp.AdditionalIcons=附加快捷方式：
chinesesimp.UninstallProgram=卸载 %1
chinesesimp.LaunchProgram=立即运行 %1

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#MyAppName}}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: files; Name: "{app}\pikpak-auto.log"
Type: files; Name: "{app}\crash.log"
