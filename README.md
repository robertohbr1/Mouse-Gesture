# MouseKeyb

**MouseKeyb** é um simulador global de atalhos e ações via gestos de mouse (4 direções: `U`, `D`, `L`, `R`) e menu circular rápido para Windows, desenvolvido em C# com WPF e .NET 10.

> [!NOTE]
> O vídeo de demonstração [`Apresentacao.mp4`](Apresentacao.mp4) foi mantido no repositório para referência visual, porém **está desatualizado** e ainda não reflete os recursos adicionados na versão 2.0 (perfis por aplicativo, ações ricas, menu circular paginado, pré-visualização ao vivo, etc.).

---

## 🚀 Recursos principais

- **Gestos de 4 Direções (`U`, `D`, `L`, `R`)**: Reconhecimento preciso por segmentos ortogonais com limiar configurável (`SegmentThreshold`).
- **Perfis por Aplicativo**: Configure gestos específicos por processo (ex.: `chrome.exe`, `code.exe`) com fallback automático para o perfil **Global**.
- **Lista de Exclusão & Modo Tela Cheia**: Desative automaticamente a interceptação em jogos ou aplicativos específicos e opcionalmente em qualquer aplicativo em tela cheia.
- **Ações Ricas (além de atalhos)**:
  - **KeyboardShortcut**: Simulação de atalhos e macros sequenciais com suporte a `Delay(ms)` e teclas estendidas (`Win`, `F1`–`F24`, mídia, etc.).
  - **RunProgram**: Execução de programas com argumentos.
  - **OpenUrl**: Abertura de links no navegador padrão.
  - **PasteText**: Cola snippets de texto fixo na janela ativa.
  - **MediaControl**: Volume (`VolumeUp`, `VolumeDown`, `VolumeMute`), `PlayPause`, `NextTrack`, `PreviousTrack` e `Stop`.
  - **Brightness**: Ajuste de brilho em modo melhor esforço (DDC/CI com fallback WMI para notebooks).
- **Menu Circular Configurável**:
  - Acionamento configurável (padrão `Ctrl` + `Botão Direito`) com centralização automática no monitor do cursor.
  - Quantidade de botões por página ajustável (**4 a 12**), **múltiplas páginas** (scroll do mouse ou setas `<` `>`), extração automática de ícones de `.exe` e fundo configurável (`DefaultImage`, `DarkVector` ou `CustomImage`).
- **Lista Rápida com Busca (`CommandListWindow`)**: Filtro instantâneo por nome, gesto, ação ou perfil, com navegação por teclado (`↑`/`↓`, `Enter`, `Esc`).
- **Rastro Neon Personalizável & Pré-visualização ao Vivo**: Cor, espessura, duração de fade, dicas direcionais após pausa e badge em tempo real mostrando `Padrão → Ação` enquanto o gesto é desenhado (com suporte completo a DPI e múltiplos monitores).
- **Gravador de Teclas e Desenho de Gestos**: Capture combinações com `WH_KEYBOARD_LL` ou desenhe o gesto diretamente com o mouse na janela de configuração, além do botão **Testar**.
- **Gatilhos e Pausa Global**: Escolha o botão do mouse para gestos (`Right`, `Middle`, `XButton1`, `XButton2`), configure atalho global para **Pausar/Retomar** e acompanhe o estado pelo ícone dinâmico na bandeja do sistema.
- **Importar, Exportar e Persistência Resiliente**: Escrita atômica de `settings.json`, backup automático (`.bak`) em caso de JSON corrompido e migração automática de schema (v1 → v2).
- **Internacionalização (i18n)**: Interface disponível em **Português (Brasil)** (`pt-BR`) e **Inglês (US)** (`en-US`).

---

## 📁 Estrutura do Projeto

```text
├── Models/          # Modelos de configuração, perfis, gatilhos e ações
├── Core/            # Reconhecedor de gestos, resolvedor de perfis e parser CLI
├── Hooks/           # Hooks Win32 de mouse/teclado e hotkey global
├── Services/        # Persistência, execução de ações, simulador, i18n, logs e ícones
├── UI/              # Janelas WPF, tema escuro compartilhado e dicionários de idioma
├── scripts/         # Scripts PowerShell de build, testes, execução e publicação
├── installer/       # Script de instalador Inno Setup
├── Properties/      # Perfis de publicação (win-x64 single-file)
├── .github/         # Workflow de CI (build e testes automatizados)
└── MouseKeyb.Tests/ # Suíte de testes automatizados (xUnit)
```

---

## 📋 Pré-requisitos

- **Sistema Operacional**: Windows 10 / 11 (64 bits recomendado).
- **SDK**: [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

---

## ⚙️ Compilação, Execução e Publicação

Execute os comandos a partir da raiz do repositório:

```powershell
# Rodar diretamente
./scripts/run.ps1

# Compilar Debug e Release
./scripts/build.ps1

# Executar todos os testes automatizados
./scripts/test.ps1

# Publicar executável single-file (win-x64)
./scripts/publish.ps1
```

Ou diretamente via `dotnet`:

```powershell
dotnet build MouseKeyb.csproj -c Release
dotnet test MouseKeyb.Tests/MouseKeyb.Tests.csproj
```

### Instalador e Integração Contínua (CI)

- **Instalador Windows**: O script Inno Setup está em [`installer/MouseKeyb.iss`](installer/MouseKeyb.iss) e empacota a saída publicada pelo perfil [`Properties/PublishProfiles/Release-win-x64.pubxml`](Properties/PublishProfiles/Release-win-x64.pubxml).
- **GitHub Actions**: O workflow [`ci.yml`](.github/workflows/ci.yml) executa restore, build em Release e toda a suíte de testes no Windows a cada `push` ou `pull_request` para `main` / `master`.

### Criar Atalho no Desktop

```powershell
$desktop = [System.Environment]::GetFolderPath('Desktop')
$repoRoot = (Get-Location).Path
$target = Join-Path $repoRoot "bin\Release\net10.0-windows\MouseKeyb.exe"
$workingDir = Split-Path $target -Parent
$shortcutPath = Join-Path $desktop "MouseKeyb.lnk"
$wshell = New-Object -ComObject WScript.Shell
$shortcut = $wshell.CreateShortcut($shortcutPath)
$shortcut.TargetPath = $target
$shortcut.WorkingDirectory = $workingDir
$shortcut.Save()
```

---

## 🎮 Gestos Padrão Configurados

O sistema já vem pré-configurado com os seguintes gestos globais:

| Nome do Comando | Movimento (Gesto) | Combinação de Teclas | Descrição do Atalho |
| :--- | :---: | :--- | :--- |
| **Browser - Fechar Aba** | `D` *(Down)* | `<Ctrl>+W` | Fecha a aba ativa do navegador |
| **Browser - Voltar** | `L` *(Left)* | `<Alt>+Left` | Volta à página anterior |
| **Browser - Avançar** | `R` *(Right)* | `<Alt>+Right` | Avança para a próxima página |
| **Browser - Nova Aba** | `U` *(Up)* | `<Ctrl>+T` | Abre uma nova aba no navegador |
| **Browser - Reabrir Aba Fechada** | `UD` *(Up-Down)* | `<Ctrl>+<Shift>+T` | Reabre a última aba que foi fechada |
| **Browser - Próxima Aba** | `DR` *(Down-Right)* | `<Ctrl>+Tab` | Alterna para a próxima aba à direita |
| **Browser - Aba Anterior** | `DL` *(Down-Left)* | `<Ctrl>+<Shift>+Tab` | Alterna para a aba à esquerda |
| **Browser - Recarregar Página** | `RU` *(Right-Up)* | `F5` | Recarrega a página atual |
| **Windows - Fechar Janela** | `UL` *(Up-Left)* | `<Alt>+F4` | Fecha o aplicativo ou janela em foco |
| **Windows - Mostrar Área de Trabalho** | `LU` *(Left-Up)* | `<Win>+D` | Minimiza todas as janelas para ver o desktop |
| **Windows - Alternar Janelas** | `LD` *(Left-Down)* | `<Win>+Tab` | Abre o Task View do Windows |

---

## 🧪 Testes Automatizados

A suíte em `MouseKeyb.Tests/` utiliza **xUnit** (11 arquivos, 50 testes) cobrindo:

- **Reconhecimento e Validação (`GestureRecognizerTests.cs`, `PatternValidationTests.cs`)**: Trajetórias em 4 direções (`U`, `D`, `L`, `R`), limiares e validação de tokens.
- **Análise de Teclas e CLI (`KeysParsingTests.cs`)**: Conversão de atalhos, `Delay(ms)`, `F1–F24`, teclas de mídia, `LWin`/`RWin` e parsing de argumentos.
- **Hook de Mouse (`MouseHookTests.cs`, `MouseHookAdvancedTests.cs`)**: Botões `Right`, `Middle`, `XButton1`, `XButton2`, menu circular configurável, `SyntheticEventTag` e timeout de watchdog.
- **Simulação e Execução (`KeyboardSimulatorTests.cs`, `ActionExecutorTests.cs`)**: `INativeInput` fake, teclas estendidas, liberação de modificadores em `finally` e execução dos 6 `ActionType`s.
- **Perfis e Persistência (`ProfileResolverTests.cs`, `SettingsStoreTests.cs`)**: Perfis por processo, fallback Global, exclusões, tela cheia, escrita atômica, backup `.bak`, migração v1→v2 e import/export.
- **Ciclo de Vida e Startup (`TrayMenuTests.cs`, `StartupServiceTests.cs`)**: Bandeja do sistema, minimização/fechamento de janela e registro de inicialização com o Windows.

---

## 📂 Arquivos de Configuração e Logs

- **Configurações**: `%APPDATA%\MouseKeyb\settings.json` (com backup automático em `settings.json.bak` se houver erro de leitura).
- **Logs estruturados (JSON)**: `%LOCALAPPDATA%\MouseKeyb\logs\mousekeyb.log` (rotação automática a cada 2 MB).

**Exemplo de Configuração (`settings.json` — Schema v2):**

```json
{
  "Version": 2,
  "Mappings": [
    {
      "Pattern": "D",
      "ActionName": "Browser - Fechar Aba",
      "ActionType": "KeyboardShortcut",
      "ActionPayload": "",
      "Keys": [
        { "Vk": 162, "Name": "Ctrl", "Type": "Down", "DelayMs": 0 },
        { "Vk": 87, "Name": "W", "Type": "Press", "DelayMs": 0 },
        { "Vk": 162, "Name": "Ctrl", "Type": "Up", "DelayMs": 0 }
      ]
    }
  ],
  "Profiles": [
    {
      "Id": "chrome-profile",
      "Name": "Chrome",
      "Enabled": true,
      "ProcessNames": ["chrome.exe"],
      "Mappings": []
    }
  ],
  "ExcludedProcesses": ["game.exe"],
  "DisableInFullscreen": false,
  "SegmentThreshold": 40.0,
  "StartWithWindows": false,
  "MinimizeToTray": true,
  "Language": "pt-BR",
  "Triggers": {
    "GestureButton": "Right",
    "CircularMenuModifier": "Ctrl",
    "CircularMenuButton": "Right",
    "TogglePauseHotkey": "Ctrl+Alt+P",
    "EnableTogglePauseHotkey": false
  },
  "Trail": {
    "ColorHex": "#FF00D2FF",
    "MatchColorHex": "#FF00E676",
    "Thickness": 5.0,
    "FadeDurationMs": 300,
    "ShowLivePreview": true,
    "ShowDirectionHints": true
  },
  "CircularMenu": {
    "ButtonsPerPage": 6,
    "BackgroundMode": "DefaultImage",
    "CustomBackgroundPath": ""
  }
}
```

---

## 📄 Licença

Este projeto é distribuído sob a licença MIT — veja o arquivo [LICENSE](LICENSE).
