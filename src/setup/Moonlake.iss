#ifndef Payload
#define Payload "..\..\..\stage12"
#endif
[Setup]
AppId=Moonlake.Wallpaper
AppName=月夜壁纸
AppVersion=1.2.0
AppPublisher=Moonlake
AppPublisherURL=https://github.com/evi398750-creator/moonlake-wallpaper
DefaultDirName={localappdata}\Programs\Moonlake
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableWelcomePage=yes
DisableFinishedPage=yes
DisableReadyPage=no
UninstallDisplayIcon={app}\月夜壁纸.exe
SetupIconFile=..\wallpaper\selector\Moon.ico
OutputDir=..\..\..\release12
OutputBaseFilename=Moonlake-Setup-x64
WizardStyle=modern
Compression=zip/1
SolidCompression=no
CloseApplications=no
RestartApplications=no
AllowCancelDuringInstall=yes
[Messages]
SetupWindowTitle=安装 %1
ReadyLabel1=即将为当前账户安装五款动态壁纸和四秒魔法开场。
ReadyLabel2a=点击「安装并播放」后将播放湖畔 · 回响。可从开始菜单切换壁纸或开启登录播放。不会创建桌面图标。
ReadyLabel2b=点击「安装并播放」后将播放湖畔 · 回响。可从开始菜单切换壁纸或开启登录播放。不会创建桌面图标。
WizardReady=月夜壁纸    /    Moonlake
ReadyMemoDir=安装位置
ButtonInstall=安装并播放(&I)
ButtonCancel=取消
WizardInstalling=正在安装月夜壁纸
InstallingLabel=正在准备湖面、城堡和灯光。
StatusExtractFiles=正在解压文件…
[Files]
Source: "{#Payload}\月夜壁纸.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Payload}\壁纸对比.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Payload}\魔法开场.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Payload}\Lumos.mp4"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Payload}\版本\Ripple.jpg"; DestDir: "{app}"; DestName: "Moonlake.jpg"; Flags: onlyifdoesntexist
Source: "{#Payload}\版本\Ripple.mp4"; DestDir: "{app}"; DestName: "Moonlake.mp4"; Flags: onlyifdoesntexist
Source: "{#Payload}\版本\Ripple.jpg"; DestDir: "{app}\版本"; Flags: ignoreversion
Source: "{#Payload}\版本\Ripple.mp4"; DestDir: "{app}\版本"; Flags: ignoreversion
Source: "{#Payload}\版本\Ripple.play.mp4"; DestDir: "{app}\版本"; Flags: ignoreversion
Source: "{#Payload}\版本\NightMail.jpg"; DestDir: "{app}\版本"; Flags: ignoreversion
Source: "{#Payload}\版本\NightMail.mp4"; DestDir: "{app}\版本"; Flags: ignoreversion
Source: "{#Payload}\版本\NightMail.play.mp4"; DestDir: "{app}\版本"; Flags: ignoreversion
Source: "{#Payload}\版本\Letter.jpg"; DestDir: "{app}\版本"; Flags: ignoreversion
Source: "{#Payload}\版本\Letter.mp4"; DestDir: "{app}\版本"; Flags: ignoreversion
Source: "{#Payload}\版本\Magic.jpg"; DestDir: "{app}\版本"; Flags: ignoreversion
Source: "{#Payload}\版本\Magic.mp4"; DestDir: "{app}\版本"; Flags: ignoreversion
Source: "{#Payload}\版本\Quiet.jpg"; DestDir: "{app}\版本"; Flags: ignoreversion
Source: "{#Payload}\版本\Quiet.mp4"; DestDir: "{app}\版本"; Flags: ignoreversion
[Icons]
Name: "{userprograms}\月夜壁纸\月夜壁纸"; Filename: "{app}\月夜壁纸.exe"
Name: "{userprograms}\月夜壁纸\壁纸对比"; Filename: "{app}\壁纸对比.exe"
Name: "{userprograms}\月夜壁纸\魔法开场"; Filename: "{app}\魔法开场.exe"
[Run]
Filename: "{app}\月夜壁纸.exe"; Parameters: "--start"; WorkingDir: "{app}"; Flags: nowait skipifsilent
[Code]
function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if CheckForMutexes('Local\Moonlake-93F440D5-instance') and not WizardSilent then
    Result := '请先从托盘退出正在运行的月夜壁纸，再重试安装。';
end;

