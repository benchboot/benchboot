; Instalador do BB Maker (Inno Setup 7). Compilado por Construir-Instalador.ps1, no CI e no Release.
;
; Privilégio mínimo: por padrão instala só para o usuário, em %LOCALAPPDATA%\Programs, sem UAC.
; "Para todos os usuários" reabre este mesmo instalador com administrador, e só essa escolha eleva.
; O app instalado sempre abre como o usuário (runasoriginaluser), nunca herda a elevação.

#ifndef Versao
  #error Passe /DVersao=X.Y.Z (SemVer do app)
#endif
#ifndef VersaoNumerica
  #error Passe /DVersaoNumerica=X.Y.Z.0 (sem sufixo de pré-lançamento)
#endif
#ifndef PastaApp
  #error Passe /DPastaApp=<pasta do app publicado, com ventoy\, LICENSE e THIRD-PARTY-NOTICES.md>
#endif

#define Nome "BB Maker"
#define Exe "BenchBoot.exe"
; Não mude o AppId: é por ele que o Windows reconhece atualizações e desinstala.
#define IdDoApp "AE7231C5-DD0D-49F3-A715-0D043B192084"

[Setup]
AppId={{{#IdDoApp}}
AppName={#Nome}
AppVersion={#Versao}
AppVerName={#Nome} {#Versao}
AppPublisher=Fabrintek
AppPublisherURL=https://github.com/benchboot/benchboot
AppSupportURL=https://github.com/benchboot/benchboot/issues
AppUpdatesURL=https://github.com/benchboot/benchboot/releases
AppCopyright=Fabrintek, licença MIT
VersionInfoVersion={#VersaoNumerica}
VersionInfoProductTextVersion={#Versao}
VersionInfoDescription=Instalador do {#Nome}
; {autopf} vira %LOCALAPPDATA%\Programs sem administrador e %ProgramFiles% para todos.
DefaultDirName={autopf}\{#Nome}
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=commandline
UsePreviousPrivileges=yes
UsePreviousAppDir=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
; Só três telas: escolha (página própria), instalando e pronto.
DisableWelcomePage=yes
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
ShowLanguageDialog=no
; Visual BenchBoot: segue o tema do Windows, papel no claro e grafite no escuro.
WizardStyle=modern dynamic windows11 hidebevels includetitlebar
WizardBackColor=#F7F4EE
WizardBackColorDynamicDark=#16171B
WizardImageFile=
WizardSmallImageFile=imagens\bb-maker-58.png,imagens\bb-maker-73.png,imagens\bb-maker-87.png,imagens\bb-maker-116.png
SetupIconFile=..\src\BenchBoot.App\Imagens\BenchBoot.ico
UninstallDisplayIcon={app}\{#Exe}
UninstallDisplayName={#Nome}
CloseApplications=yes
RestartApplications=no
SetupLogging=yes
Compression=lzma2/max
SolidCompression=yes
OutputBaseFilename=BB-Maker-{#Versao}-win-x64-setup
; Assinatura de código (futura, SignPath): o workflow passa /DAssinar e /S"assinatura=...".
#ifdef Assinar
SignTool=assinatura
SignedUninstaller=yes
#endif

[Languages]
; Segue o idioma de exibição do Windows (LanguageDetectionMethod=uilanguage, o padrão). Num idioma sem
; tradução vale o primeiro da lista: inglês, como no app. Português do Brasil e de Portugal caem no ptbr;
; qualquer espanhol (América Latina ou Espanha) cai no es, com os textos próprios em espanhol da América Latina.
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "ptbr"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"

[CustomMessages]
ptbr.TituloEscolha=Instalar o BB Maker
ptbr.SubtituloEscolha=Monta o pendrive de atendimento com o Ventoy e as ISOs do BenchBoot.
ptbr.SoParaMim=Só para mim (recomendado)
ptbr.SoParaMimDescricao=Não pede administrador. Só a sua conta vê o atalho.
ptbr.ParaTodos=Para todos os usuários
ptbr.ParaTodosDescricao=O Windows pede administrador uma vez, para instalar.
ptbr.AtalhoNaMesa=Atalho na área de trabalho
ptbr.OutraPasta=Escolher outra pasta
ptbr.PromptPasta=Escolha a pasta onde o BB Maker vai ficar:
ptbr.Licenca=Ao instalar, você aceita a licença MIT e os avisos de terceiros que vão junto, na pasta do app.
ptbr.BotaoInstalar=Instalar
ptbr.TituloAtualizar=Atualizar o BB Maker
ptbr.SubtituloAtualizar=Instala a versão %1 por cima da %2, na mesma pasta. Seus dados ficam.
ptbr.ElevacaoNegada=O Windows não deu permissão de administrador. Escolha "Só para mim" ou tente de novo.
ptbr.AbrirAgora=Abrir o BB Maker agora
ptbr.ApagarDados=Apagar também a sessão, o histórico e os registros do BB Maker desta conta?%nAs ISOs já baixadas ficam guardadas para a próxima instalação.%n%n%1
ptbr.ApagarCache=Apagar também as ISOs já baixadas?%nSe for reinstalar o BB Maker, deixe-as: assim ele não baixa tudo de novo.%n%n%1
en.TituloEscolha=Install BB Maker
en.SubtituloEscolha=Builds the service USB drive with Ventoy and the BenchBoot ISOs.
en.SoParaMim=Just for me (recommended)
en.SoParaMimDescricao=No administrator needed. Only your account gets the shortcut.
en.ParaTodos=For all users
en.ParaTodosDescricao=Windows asks for administrator once, to install.
en.AtalhoNaMesa=Desktop shortcut
en.OutraPasta=Choose another folder
en.PromptPasta=Choose the folder for BB Maker:
en.Licenca=By installing, you accept the MIT license and the third-party notices included in the app folder.
en.BotaoInstalar=Install
en.TituloAtualizar=Update BB Maker
en.SubtituloAtualizar=Installs version %1 over %2, in the same folder. Your data stays.
en.ElevacaoNegada=Windows did not grant administrator permission. Choose "Just for me" or try again.
en.AbrirAgora=Open BB Maker now
en.ApagarDados=Also delete BB Maker session, history and logs for this account?%nDownloaded ISOs are kept for the next installation.%n%n%1
en.ApagarCache=Also delete the downloaded ISOs?%nIf you will reinstall BB Maker, keep them: it will not download everything again.%n%n%1
es.TituloEscolha=Instalar BB Maker
es.SubtituloEscolha=Prepara la memoria USB de servicio técnico con Ventoy y las ISO de BenchBoot.
es.SoParaMim=Solo para mí (recomendado)
es.SoParaMimDescricao=No pide administrador. Solo tu cuenta ve el acceso directo.
es.ParaTodos=Para todos los usuarios
es.ParaTodosDescricao=Windows pide administrador una vez, para instalar.
es.AtalhoNaMesa=Acceso directo en el escritorio
es.OutraPasta=Elegir otra carpeta
es.PromptPasta=Elige la carpeta donde se instalará BB Maker:
es.Licenca=Al instalar, aceptas la licencia MIT y los avisos de terceros que vienen en la carpeta de la app.
es.BotaoInstalar=Instalar
es.TituloAtualizar=Actualizar BB Maker
es.SubtituloAtualizar=Instala la versión %1 sobre la %2, en la misma carpeta. Tus datos se conservan.
es.ElevacaoNegada=Windows no dio permiso de administrador. Elige "Solo para mí" o inténtalo de nuevo.
es.AbrirAgora=Abrir BB Maker ahora
es.ApagarDados=¿Borrar también la sesión, el historial y los registros de BB Maker de esta cuenta?%nLas ISO ya descargadas se conservan para la próxima instalación.%n%n%1
es.ApagarCache=¿Borrar también las ISO ya descargadas?%nSi vas a reinstalar BB Maker, consérvalas: así no vuelve a descargar todo.%n%n%1

[Files]
Source: "{#PastaApp}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#Nome}"; Filename: "{app}\{#Exe}"
Name: "{autodesktop}\{#Nome}"; Filename: "{app}\{#Exe}"; Check: QuerAtalhoNaMesa

[Run]
Filename: "{app}\{#Exe}"; Description: "{cm:AbrirAgora}"; Flags: nowait postinstall skipifsilent runasoriginaluser

[Code]
const
  ChaveDesinstalar = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{{#IdDoApp}}_is1';
  ErroCancelado = 1223; { ERROR_CANCELLED: o usuário recusou o UAC }

var
  PaginaEscolha: TWizardPage;
  OpcaoSoParaMim, OpcaoParaTodos: TNewRadioButton;
  DescricaoSoParaMim, DescricaoParaTodos, CaminhoSoParaMim, CaminhoParaTodos: TNewStaticText;
  AtalhoNaMesa: TNewCheckBox;
  LinkOutraPasta, AvisoLicenca: TNewStaticText;
  VersaoAnterior: String;
  Relancado: Boolean;

function EhAtualizacao: Boolean;
begin
  Result := VersaoAnterior <> '';
end;

function QuerAtalhoNaMesa: Boolean;
begin
  Result := AtalhoNaMesa.Checked;
end;

function NovoTexto(Pai: TWinControl; Texto: String; Topo: Integer; Recuo: Integer): TNewStaticText;
begin
  Result := TNewStaticText.Create(PaginaEscolha);
  Result.Parent := Pai;
  Result.AutoSize := False;
  Result.WordWrap := True;
  Result.Left := Recuo;
  Result.Width := Pai.ClientWidth - Recuo;
  Result.Top := Topo;
  Result.Caption := Texto;
  Result.AdjustHeight;
end;

function NovaOpcao(Texto: String; Topo: Integer): TNewRadioButton;
begin
  Result := TNewRadioButton.Create(PaginaEscolha);
  Result.Parent := PaginaEscolha.Surface;
  Result.Left := 0;
  Result.Top := Topo;
  Result.Width := PaginaEscolha.SurfaceWidth;
  Result.Height := ScaleY(20);
  Result.Caption := Texto;
  Result.Font.Style := [fsBold];
end;

procedure EscolherOutraPasta(Sender: TObject);
var
  Pasta: String;
begin
  Pasta := WizardForm.DirEdit.Text;
  if BrowseForFolder(CustomMessage('PromptPasta'), Pasta, True) then
  begin
    WizardForm.DirEdit.Text := Pasta;
    if OpcaoParaTodos.Checked then
      CaminhoParaTodos.Caption := Pasta
    else
      CaminhoSoParaMim.Caption := Pasta;
  end;
end;

procedure TrocarModo(Sender: TObject);
begin
  { A pasta padrão muda com o modo; uma pasta escolhida à mão volta ao padrão do novo modo. }
  if OpcaoParaTodos.Checked then
    WizardForm.DirEdit.Text := CaminhoParaTodos.Caption
  else
    WizardForm.DirEdit.Text := CaminhoSoParaMim.Caption;
end;

procedure CriarPaginaEscolha;
var
  EscolhaDoAtalho: String;
  Topo, Recuo: Integer;
  PastaDoUsuario, PastaDeTodos: String;
begin
  PaginaEscolha := CreateCustomPage(wpWelcome, CustomMessage('TituloEscolha'), CustomMessage('SubtituloEscolha'));
  Recuo := ScaleX(20);
  PastaDoUsuario := ExpandConstant('{localappdata}\Programs\{#Nome}');
  PastaDeTodos := ExpandConstant('{commonpf64}\{#Nome}');

  Topo := 0;
  OpcaoSoParaMim := NovaOpcao(CustomMessage('SoParaMim'), Topo);
  DescricaoSoParaMim := NovoTexto(PaginaEscolha.Surface, CustomMessage('SoParaMimDescricao'), Topo + ScaleY(22), Recuo);
  CaminhoSoParaMim := NovoTexto(PaginaEscolha.Surface, PastaDoUsuario, DescricaoSoParaMim.Top + DescricaoSoParaMim.Height + ScaleY(2), Recuo);

  Topo := CaminhoSoParaMim.Top + CaminhoSoParaMim.Height + ScaleY(16);
  OpcaoParaTodos := NovaOpcao(CustomMessage('ParaTodos'), Topo);
  DescricaoParaTodos := NovoTexto(PaginaEscolha.Surface, CustomMessage('ParaTodosDescricao'), Topo + ScaleY(22), Recuo);
  CaminhoParaTodos := NovoTexto(PaginaEscolha.Surface, PastaDeTodos, DescricaoParaTodos.Top + DescricaoParaTodos.Height + ScaleY(2), Recuo);

  Topo := CaminhoParaTodos.Top + CaminhoParaTodos.Height + ScaleY(18);
  AtalhoNaMesa := TNewCheckBox.Create(PaginaEscolha);
  AtalhoNaMesa.Parent := PaginaEscolha.Surface;
  AtalhoNaMesa.Top := Topo;
  AtalhoNaMesa.Width := PaginaEscolha.SurfaceWidth div 2;
  AtalhoNaMesa.Height := ScaleY(20);
  AtalhoNaMesa.Caption := CustomMessage('AtalhoNaMesa');
  { A escolha vem por /ATALHO=1 (instalação silenciosa e a reaberta com administrador); sem ele,
    vale a escolha da instalação anterior, guardada no registro de desinstalação. }
  EscolhaDoAtalho := ExpandConstant('{param:ATALHO|}');
  if EscolhaDoAtalho = '' then
    EscolhaDoAtalho := GetPreviousData('AtalhoNaMesa', '0');
  AtalhoNaMesa.Checked := EscolhaDoAtalho = '1';

  LinkOutraPasta := TNewStaticText.Create(PaginaEscolha);
  LinkOutraPasta.Parent := PaginaEscolha.Surface;
  LinkOutraPasta.Caption := CustomMessage('OutraPasta');
  LinkOutraPasta.Font.Style := [fsUnderline];
  LinkOutraPasta.Cursor := crHand;
  LinkOutraPasta.Top := Topo + ScaleY(2);
  LinkOutraPasta.Left := PaginaEscolha.SurfaceWidth - LinkOutraPasta.Width;
  LinkOutraPasta.OnClick := @EscolherOutraPasta;

  AvisoLicenca := NovoTexto(PaginaEscolha.Surface, CustomMessage('Licenca'), Topo + ScaleY(34), 0);

  OpcaoSoParaMim.Checked := not IsAdminInstallMode;
  OpcaoParaTodos.Checked := IsAdminInstallMode;
  OpcaoSoParaMim.OnClick := @TrocarModo;
  OpcaoParaTodos.OnClick := @TrocarModo;
  { Já com administrador, o modo está decidido: instalar "só para mim" elevado gravaria no perfil errado. }
  OpcaoSoParaMim.Enabled := not IsAdminInstallMode;

  if EhAtualizacao then
  begin
    { Atualização: mesmo modo e mesma pasta da instalação anterior; nada para escolher. }
    PaginaEscolha.Caption := CustomMessage('TituloAtualizar');
    PaginaEscolha.Description := FmtMessage(CustomMessage('SubtituloAtualizar'), ['{#Versao}', VersaoAnterior]);
    OpcaoSoParaMim.Visible := False;
    OpcaoParaTodos.Visible := False;
    DescricaoSoParaMim.Visible := False;
    DescricaoParaTodos.Visible := False;
    CaminhoSoParaMim.Visible := False;
    CaminhoParaTodos.Visible := False;
    LinkOutraPasta.Visible := False;
    AtalhoNaMesa.Top := 0;
    AvisoLicenca.Top := ScaleY(34);
  end;
end;

procedure EsconderImagemGrande;
begin
  { Sem a imagem lateral antiga: a tela de "pronto" usa a largura toda. }
  WizardForm.WizardBitmapImage2.Visible := False;
  WizardForm.FinishedHeadingLabel.Left := WizardForm.WizardBitmapImage2.Left + ScaleX(40);
  WizardForm.FinishedHeadingLabel.Width := WizardForm.ClientWidth - WizardForm.FinishedHeadingLabel.Left - ScaleX(40);
  WizardForm.FinishedLabel.Left := WizardForm.FinishedHeadingLabel.Left;
  WizardForm.FinishedLabel.Width := WizardForm.FinishedHeadingLabel.Width;
  WizardForm.RunList.Left := WizardForm.FinishedHeadingLabel.Left;
  WizardForm.RunList.Width := WizardForm.FinishedHeadingLabel.Width;
end;

procedure RegisterPreviousData(PreviousDataKey: Integer);
begin
  if AtalhoNaMesa.Checked then
    SetPreviousData(PreviousDataKey, 'AtalhoNaMesa', '1')
  else
    SetPreviousData(PreviousDataKey, 'AtalhoNaMesa', '0');
end;

function InitializeSetup: Boolean;
begin
  if not RegQueryStringValue(HKA, ChaveDesinstalar, 'DisplayVersion', VersaoAnterior) then
    VersaoAnterior := '';
  Result := True;
end;

procedure InitializeWizard;
begin
  CriarPaginaEscolha;
  EsconderImagemGrande;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = PaginaEscolha.ID then
    WizardForm.NextButton.Caption := CustomMessage('BotaoInstalar');
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  { Reaberto com administrador depois de "Para todos": a escolha já foi feita. }
  Result := (PageID = PaginaEscolha.ID) and IsAdminInstallMode and (ExpandConstant('{param:ESCOLHIDO|0}') = '1');
end;

function ReabrirParaTodos: Boolean;
var
  Parametros: String;
  Erro: Integer;
begin
  Parametros := '/ALLUSERS /ESCOLHIDO=1 /LANG=' + ActiveLanguage;
  if AtalhoNaMesa.Checked then
    Parametros := Parametros + ' /ATALHO=1';
  if CompareText(WizardForm.DirEdit.Text, ExpandConstant('{commonpf64}\{#Nome}')) <> 0 then
    Parametros := Parametros + ' /DIR=' + AddQuotes(WizardForm.DirEdit.Text);
  Result := ShellExec('runas', ExpandConstant('{srcexe}'), Parametros, '', SW_SHOWNORMAL, ewNoWait, Erro);
  if not Result and (Erro <> ErroCancelado) then
    Log(Format('Falha ao reabrir com administrador: %d', [Erro]));
  if not Result then
    MsgBox(CustomMessage('ElevacaoNegada'), mbInformation, MB_OK);
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (CurPageID = PaginaEscolha.ID) and OpcaoParaTodos.Checked and not IsAdminInstallMode then
  begin
    { Só esta escolha eleva: o instalador sem administrador se fecha e a cópia elevada continua. }
    if ReabrirParaTodos then
    begin
      Relancado := True;
      WizardForm.Close;
    end;
    Result := False;
  end;
end;

procedure CancelButtonClick(CurPageID: Integer; var Cancel, Confirm: Boolean);
begin
  if Relancado then
    Confirm := False;
end;

{ Apaga tudo em Dados menos a pasta Cache (as ISOs baixadas). }
procedure ApagarMenosOCache(const Dados: String);
var
  Busca: TFindRec;
  Caminho: String;
begin
  if not FindFirst(Dados + '\*', Busca) then
    Exit;
  try
    repeat
      if (Busca.Name <> '.') and (Busca.Name <> '..') and (CompareText(Busca.Name, 'Cache') <> 0) then
      begin
        Caminho := Dados + '\' + Busca.Name;
        if Busca.Attributes and FILE_ATTRIBUTE_DIRECTORY <> 0 then
          DelTree(Caminho, True, True, True)
        else
          DeleteFile(Caminho);
      end;
    until not FindNext(Busca);
  finally
    FindClose(Busca);
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Dados, Cache: String;
begin
  { Os dados do usuário só saem se ele pedir; no modo silencioso ficam.
    As ISOs baixadas (Cache) têm pergunta própria: por padrão ficam, para a reinstalação não baixar de novo. }
  if CurUninstallStep <> usPostUninstall then
    Exit;
  Dados := ExpandConstant('{localappdata}\BenchBoot');
  if UninstallSilent or not DirExists(Dados) then
    Exit;
  if MsgBox(FmtMessage(CustomMessage('ApagarDados'), [Dados]), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
    ApagarMenosOCache(Dados);
  Cache := Dados + '\Cache';
  if DirExists(Cache) and
     (MsgBox(FmtMessage(CustomMessage('ApagarCache'), [Cache]), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES) then
    DelTree(Cache, True, True, True);
end;
