[English](README.md) | **Português** | [Español](README.es.md)

<img src="docs/icone.png" alt="" width="96">

# Open Haylou

**Para o Haylou S40, no Windows.** Projeto independente, sem ligação com a Haylou.

A alternativa open source ao **Haylou Sound** para o headset Haylou S40. Roda direto no Windows 11 e conversa com o headset por Bluetooth: sem celular, sem emulador e sem conta.

![O app com o espectro ao vivo, o controle de mídia e os ajustes do headset](docs/tela.png)

[**Baixar a versão mais nova**](../../releases/latest)

## Por que usar no lugar do Haylou Sound

| | Open Haylou | Haylou Sound |
|---|---|---|
| Onde roda | Windows 11, nativo | Android e iOS |
| Conta | Não tem | Conta Haylou ou modo visitante |
| Permissão de localização | Nunca pede | Pede, para achar o headset |
| SDK do Facebook e Google Analytics | Nenhum | Traz os dois |
| Código | Aberto, GPL-3.0 | Fechado |
| Curvas de EQ próprias | Sem limite | Até 8 |
| Importar e exportar curvas (Equalizer APO, AutoEq) | Sim | Não |
| Comparar duas curvas com um botão e desfazer | Sim | Não |
| Espectro ao vivo do que está tocando | Sim | Não |
| Perfil por programa ou jogo | Sim | Não |
| Transparência automática em chamadas | Sim | Não |
| Atalhos de teclado | Sim | Não |
| Codec em uso e escolha entre AAC e SBC no PC | Sim | Não |

**Onde o Haylou Sound ainda ganha:** funciona longe do PC, aceita outros modelos da Haylou, tem uma biblioteca de curvas prontas (Sound Market), restaura o padrão de fábrica e é o caminho comprovado para atualizar o firmware.

<sub>O Haylou Sound foi conferido no pacote de Android, versão 1.5.8, em dezembro de 2026. A versão de iOS pode ser diferente. O Exodus Privacy também lista os [rastreadores achados na versão 1.3.7](https://reports.exodus-privacy.eu.org/en/reports/520069).</sub>

## O que faz

- **Equalizador:** 10 bandas arrastáveis, as predefinições do headset, curvas com nome, comparar, desfazer com Ctrl+Z e importar ou exportar em `.txt`
- **Espectro ao vivo:** detalhado, em 10 bandas alinhadas ao equalizador ou em barras, com queda, quadros por segundo e atraso do Bluetooth ajustáveis. A cor da janela acompanha o som. A curva aparece quando você mexe no equalizador
- **Controle de mídia:** o que está tocando no PC, anterior, tocar ou pausar e próxima
- **Ruído:** ANC com força e filtro de vento, adaptativo e transparência
- **Som:** áudio espacial (dinâmico ou estático, com as cenas Música, Corrida e Filme), modo jogo, LDAC e dois aparelhos
- **Automação:** perfis que entram quando um programa abre e saem quando ele fecha, e transparência enquanto um programa usa o microfone
- **Codec:** qual está em uso, a taxa real em AAC e a escolha entre AAC e SBC
- **Windows:** ícone na bandeja com bateria e modos de ruído, atalhos, aviso de bateria baixa, início com o Windows, microfone do headset ligado ou desligado e janela sempre no topo
- **Headset:** renomear, encontrar, atualizar o firmware e opções ocultas (experimental)
- Em português, inglês e espanhol, com tema claro, escuro ou preto (OLED) e a cor de destaque que você escolher, ou a cor da capa da música que está tocando

## Instalar

1. Baixe o `.zip` em [Releases](../../releases/latest) e extraia a pasta.
2. Conecte o S40 ao Windows pelo Bluetooth.
3. Abra `S40.exe`.

O programa não tem assinatura digital, então o Windows pode mostrar um aviso do SmartScreen na primeira vez. Não precisa instalar o .NET. Requer Windows 11 de 64 bits (x64).

## O que precisa de administrador

O app roda como usuário comum. O Windows só mostra o pedido de permissão quando você usa uma destas três funções:

| Função | Por quê |
|---|---|
| Medir o codec em uso (botão **Medir**) | Lê o tráfego Bluetooth do PC durante a medição |
| Trocar entre AAC e SBC | Muda uma opção do driver Bluetooth do Windows |
| Ligar ou desligar o microfone do headset | Ativa ou desativa um dispositivo do Windows |

Todo o resto funciona sem isso: equalizador, ruído, áudio espacial, espectro, mídia, perfis, atalhos e atualização do firmware. Se você recusar o pedido, só aquela função deixa de funcionar.

## Bom saber

- O headset conversa com um app por vez. Se você usa o Haylou Sound neste PC por um emulador de Android, feche-o antes.
- Fechar a janela deixa o app na bandeja. Para encerrar, use **Sair** no ícone.
- **Encontrar:** o headset apita cada vez mais alto até você parar. Só funciona com ele ligado e conectado ao PC.
- **Áudio espacial:** ligar desliga o LDAC, e o headset reconecta em alguns segundos.
- **LDAC:** a opção serve para celulares e outros aparelhos que enviam LDAC. No PC ela não muda nada, porque o driver de áudio do Windows não envia LDAC.
- **Trocar o codec** muda uma opção do driver do Windows (`BluetoothAacEnable`), vale para todos os fones do PC e reinicia o Bluetooth. Escolher AAC desfaz. Se um vídeo aberto parar com erro de áudio, recarregue a página.
- **SBC:** o app mostra o máximo calculado do S40 (245 kbps), porque o chip Bluetooth codifica o som e não informa a taxa real.
- **Microfone do headset:** quando um programa usa esse microfone, o Bluetooth passa para o modo de chamada e o som piora. Desligar evita isso.
- **Opções ocultas:** existem no código do app original, mas ainda não sabemos como funcionam no S40. Se você mudar o que os botões do headset fazem, o app não consegue voltar ao que era.
- **Predefinições:** o headset não informa a curva delas, então o desenho é só ilustrativo.
- **Pasta de ajustes:** o app se chamava Haylou S40, então o programa continua sendo `S40.exe` e os seus ajustes ficam em `%LOCALAPPDATA%\HaylouS40`.
- **Privacidade:** o espectro usa a saída de som do PC, não o microfone, e nada é gravado nem enviado. O app só acessa a internet para ver no GitHub se há versão nova, uma vez por dia (dá para desligar), e o servidor da Haylou quando você procura uma atualização do headset.
- **Atualização do firmware:** o arquivo vem do servidor da Haylou e só é gravado depois que você confirma. Foi testada **só com um headset simulado**. Se preferir não arriscar, use o Haylou Sound no celular.

Testado com um único S40. Ainda falta testar no headset real: salvar um nome novo, o bipe de "Encontrar", a função dos botões e a atualização do firmware.

## Compilar

Com o SDK do .NET 10:

```
dotnet publish app -c Release -o programa
```

O protocolo do headset está em [docs/protocolo.md](docs/protocolo.md).

## Licença

[GPL-3.0](LICENSE): você pode usar, estudar, mudar e compartilhar, e as versões modificadas que distribuir precisam continuar abertas, na mesma licença. Como permissão adicional da seção 7, ele pode ser combinado e distribuído com o runtime do Microsoft .NET, o Windows App SDK e o Win2D.

Projeto independente, sem ligação com a Haylou nem aprovação dela. Haylou e Haylou Sound são nomes dos seus donos.
