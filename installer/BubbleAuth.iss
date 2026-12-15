#ifndef MyAppVersion
  #define MyAppVersion "1.0.0"
#endif
#ifndef MyTag
  #define MyTag "v" + MyAppVersion
#endif
#ifndef MyPublishDir
  #define MyPublishDir "..\publish\standalone"
#endif
#ifndef MyOutputDir
  #define MyOutputDir "..\publish\artifacts"
#endif

[Setup]
; Inno Setup escapes only the opening brace of the stable upgrade GUID.
AppId={{B4A8D3C2-7F1E-4A93-9C4D-2E8B5F1A6C90}
AppName=BubbleAuth
AppVersion={#MyAppVersion}
AppVerName=BubbleAuth {#MyAppVersion}
AppPublisher=biu99sia
AppPublisherURL=https://github.com/biu99sia/BubbleAuth
AppSupportURL=https://github.com/biu99sia/BubbleAuth/issues
AppUpdatesURL=https://github.com/biu99sia/BubbleAuth/releases
DefaultDirName={autopf}\BubbleAuth
DefaultGroupName=BubbleAuth
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir={#MyOutputDir}
OutputBaseFilename=BubbleAuth-Setup-{#MyTag}-win-x64
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=force
RestartApplications=no
UninstallDisplayIcon={app}\BubbleAuth.exe

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#MyPublishDir}\BubbleAuth.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\BubbleAuth"; Filename: "{app}\BubbleAuth.exe"
Name: "{autodesktop}\BubbleAuth"; Filename: "{app}\BubbleAuth.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\BubbleAuth.exe"; Description: "{cm:LaunchProgram,BubbleAuth}"; Flags: nowait postinstall skipifsilent
