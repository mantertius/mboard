# mboard4win

Teclado na tela para Windows 10 e 11, com **digitação por deslize**, sugestões, autocorreção
e acentuação automática, em **português (Brasil)** e **inglês**. Roda nativo: sem emulador,
sem Android, sem internet e sem conta.

O texto vai para a janela onde você estava escrevendo (Bloco de Notas, navegador, Word,
chat). O teclado nunca pega o foco.

> Estado: versão 0.1, primeira de todas. O motor tem testes automáticos; a janela foi
> compilada, mas ainda não foi testada num Windows de verdade. Veja "Limitações".

## O que tem

- **Deslize**: arraste o dedo, a caneta ou o mouse pelas letras sem soltar. A palavra sai
  com espaço antes da seguinte, e as alternativas aparecem na faixa de cima.
- **Sugestões** enquanto digita tecla a tecla: completa a palavra e corrige erro de
  digitação, pesando menos as teclas vizinhas ("qyero" vira "quero").
- **Acento sozinho**: "nao", "voce", "coracao" viram "não", "você", "coração" ao apertar
  espaço. Apagar logo depois desfaz a correção e o teclado aprende a palavra.
- **Acentos na mão**: segure a, e, i, o, u, c ou n para escolher á, ã, ç e companhia.
- **Maiúscula automática** no começo de frase; Shift duas vezes trava em CAPS.
- **Dois espaços** viram ponto final.
- **Aprende com você**: palavras novas e a próxima palavra mais provável depois de cada
  palavra. Tudo fica só no computador, em `%APPDATA%\mboard4win\user.json`.
- **Teclas de PC** (opcional): Esc, Tab, Ctrl, Alt, Win, setas e Del. Ctrl, Alt e Win valem
  para a próxima tecla; toque duas vezes para travar. Ex.: Ctrl e depois c = copiar.
- **Lê o texto do campo** (pela Automação da Interface do Windows): sabe o que está antes do
  cursor, então põe espaço e maiúscula certos mesmo depois de você clicar em outro ponto ou
  usar o teclado físico. Campo de senha nunca é lido. Dá para desligar.
- **Palavra nova vira palavra do deslize**: digitou duas vezes (ou desfez a correção), ela
  entra no dicionário e passa a sair deslizando.
- **?123 deslizando**: segure ?123, arraste até o símbolo e solte; ele é escrito e o teclado
  volta às letras.
- **Mostrar o teclado**: botão redondo flutuante (arrastável) quando o teclado está
  escondido, atalho global (padrão Ctrl+Alt+K) e clique no ícone da bandeja.
- **Personalizar** (bandeja, ou o botão `...` no teclado): 8 temas e um personalizado com
  cores próprias, bordas das teclas, rastro do deslize, prévia da tecla ao tocar,
  arredondamento, espaço entre teclas, tamanho das letras, largura e altura das teclas,
  linha de números, teclas de PC, opacidade, **transparência quando parado** (tempo e
  opacidade mínima configuráveis) e, num segundo estágio, **recolher no botão flutuante**
  depois de mais tempo parado (padrão 30 s; um toque no botão traz o teclado de volta), deslize, autocorreção, maiúscula automática, dois
  espaços viram ponto e tempo de segurar para acentos.
- **Atualiza sozinho**: cada push na `master` gera uma release, e o teclado avisa na bandeja
  quando há versão nova; um clique baixa e troca o programa.

## Instalar

1. Baixe `mboard4win.exe` da release mais nova em **Releases**.
2. Rode. É um arquivo só e não precisa instalar o .NET.

Como o executável não tem assinatura, o SmartScreen avisa na primeira vez: **Mais
informações** e depois **Executar assim mesmo**.

## Compilar

Precisa do [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
dotnet test tests/Mboard.Engine.Tests
dotnet run --project src/Mboard.App
# executável único:
dotnet publish src/Mboard.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
```

O motor (`src/Mboard.Engine`) é .NET puro e os testes rodam também em Linux e macOS. O app
(`src/Mboard.App`) compila em qualquer sistema, mas só roda no Windows.

## Como funciona

| Parte | Arquivo |
|---|---|
| Reconhecimento do deslize: compara o traço com o "desenho" de cada palavra no teclado, pela posição, pela forma, pelas letras visitadas em ordem, pelo começo e fim e pelo comprimento, e combina com a frequência da palavra. Baseado no SHARK2 (Kristensson e Zhai, 2004). | `src/Mboard.Engine/SwipeDecoder.cs` |
| Sugestões, correção e acentuação | `src/Mboard.Engine/Suggester.cs` |
| Regras de digitação (espaço automático, desfazer correção, pontuação, maiúsculas) | `src/Mboard.Engine/TypingSession.cs` |
| Disposição das teclas | `src/Mboard.Engine/KeyGrid.cs`, `KeyboardLayout.cs` |
| Dicionários (200 mil palavras por idioma) | `data/`, gerados por `tools/build_lexicon.py` |
| Janela que não pega foco e envio das teclas pelo `SendInput` | `src/Mboard.App/` |

Medida de regressão (teste `Acerto_com_tracos_sinteticos`): com traços sintéticos imitando a
mão nas palavras comuns, a primeira sugestão acerta cerca de 91% em português e 92% em
inglês, e a palavra certa está entre as três primeiras em 98% e 99%. Traço de gente é
diferente do sintético, então o acerto real deve ser menor.

## Limitações

- **Leitura do texto depende do programa.** Bloco de Notas, Word, navegadores e a maioria
  dos apps expõem o texto; terminais e alguns apps antigos não. Nesses, o teclado volta a
  saber só o que ele mesmo escreveu.
- **Dicionário vem de legendas de filme** (200 mil palavras por idioma), então palavras de
  escrita técnica podem ter frequência baixa (ex.: "telhado" ganha de "teclado" no
  deslize). O teclado aprende as que você usa.
- Janelas de programas rodando como administrador não recebem as teclas, a menos que o
  mboard4win também rode como administrador (regra do Windows).
- Toque na tela: o toque chega como mouse. Ainda não foi testado em tela sensível ao toque.
- Ainda não tem: digitação por voz, emoji, área de transferência, outros idiomas.

## Licença

Código: MIT (`LICENSE`). Dicionários: CC BY-SA 4.0, derivados do
[FrequencyWords](https://github.com/hermitdave/FrequencyWords) (`data/LICENSE.md`).

A ideia veio do [GboardIME](https://github.com/alienware377/GboardIME-Google-Keyboard-on-Windows),
que roda o Gboard dentro de um emulador. Nenhum código dele foi copiado. Este projeto não
tem relação com o Google nem com o Gboard.
