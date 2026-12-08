# Changelog

Todas as mudanças relevantes deste projeto são documentadas neste arquivo.

## [2.0.0] - 2026-12-08

### Adicionado
- **Perfis por Aplicativo (`AppProfile`, `ProfileResolver`)**: Gestos específicos por processo (com seleção rápida a partir de janelas abertas) e fallback automático para o perfil Global.
- **Lista de Exclusão e Modo Tela Cheia**: Bloqueio de gestos para processos configurados e opção para desativar gestos em aplicativos em tela cheia (`WindowProcessInspector`).
- **Novos Tipos de Ação (`ActionType`, `ActionExecutor`)**: Além de `KeyboardShortcut` (com suporte a `Delay(ms)` em macros), agora suporta `RunProgram`, `OpenUrl`, `PasteText`, `MediaControl` e `Brightness` (DDC/CI com fallback WMI).
- **Menu Circular Evoluído (`CircularMenuWindow`, `ButtonConfigWindow`)**: Quantidade configurável de botões por página (4–12), paginação por scroll ou botões `<` / `>`, extração automática de ícones de `.exe` (`AppIconExtractor`) e fundo configurável (`DefaultImage`, `DarkVector`, `CustomImage`).
- **Gatilhos Configuráveis e Pausa Global**: Seleção do botão do mouse para gestos (`Right`, `Middle`, `XButton1`, `XButton2`), combinação configurável do menu circular, hotkey global para Pausar/Retomar (`GlobalHotkeyManager`) e ícone dinâmico na bandeja (`TrayIconGenerator`).
- **Rastro Personalizável e Pré-visualização ao Vivo (`OverlayWindow`)**: Configuração de cor, cor de destaque, espessura e fade do rastro, além de badge ao vivo `Padrão → Ação`.
- **Desenho de Gestos e Teste na UI (`MainWindow`)**: Modal para desenhar gestos com o mouse, botão **Testar**, busca instantânea na `MainWindow` e `CommandListWindow`, além de importar, exportar e restaurar padrões.
- **Internacionalização (i18n)**: Suporte a `pt-BR` e `en-US` com troca em tempo real (`LocalizationService`).
- **Infraestrutura e Testes**: Organização em `Models/`, `Core/`, `Hooks/`, `Services/`, `UI/`, `scripts/`, perfil de publicação `win-x64` single-file, script Inno Setup (`installer/MouseKeyb.iss`), workflow CI (`.github/workflows/ci.yml`), licença `LICENSE` (MIT) e 6 novas suítes de testes unitários (totalizando 50 testes).

### Corrigido e Aprimorado
- **DPI e Múltiplos Monitores**: Conversão de coordenadas físicas para DIPs em `OverlayWindow`, atualização dinâmica em `DisplaySettingsChanged` e posicionamento do `CircularMenuWindow` no monitor do cursor.
- **Hook de Mouse (`MouseHook`)**: Leitura `unsafe` zero-alloc de `MSLLHOOKSTRUCT`, comparação de distância ao quadrado, substituição de `mouse_event` por `SendInput` com `dwExtraInfo` (`SyntheticEventTag`), watchdog de 15s contra botão preso e log seguro no `Stop()`.
- **Simulador de Teclado (`KeyboardSimulator`)**: `INativeInput` injetável, unificação do fluxo de entrada, ampliação de `IsExtendedKey` (`LWin`, `RWin`, `Apps`, `PrintScreen`, mídia) e liberação garantida de modificadores em bloco `finally`.
- **Persistência e Logs (`SettingsStore`, `SettingsService`, `StructuredLogger`)**: Estado centralizado em memória, escrita atômica (`.tmp`), backup automático (`.bak`) para JSON corrompido, migração de schema v1→v2 e log thread-safe em `%LOCALAPPDATA%\MouseKeyb\logs\mousekeyb.log` com rotação em 2 MB.
- **Gravador de Teclas e Parser (`GestureMapping`, `MainWindow.Recording`)**: Correção de `RWIN` (`0x5C`), suporte a `F1–F24` e teclas de mídia, correção do atalho padrão (`<Ctrl>+C`) e suporte a gravação de teclas repetidas em sequência.
