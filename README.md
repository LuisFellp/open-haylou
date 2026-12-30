# Haylou S40 para Windows

App não oficial para controlar o headset Haylou S40 pelo Windows 11, por Bluetooth, sem o app do celular.

![Tela do app com o equalizador personalizado](docs/tela.png)

## O que faz

- Equalizador com 10 bandas arrastáveis, as predefinições do headset e curvas salvas com nome
- Importar e exportar curvas em `.txt`, no formato do Equalizer APO e do AutoEq
- ANC (com força e redução de vento), adaptativo e transparência
- Áudio espacial (dinâmico ou estático, com as cenas Música, Corrida e Filme), modo jogo, LDAC e dois aparelhos
- Modo jogo automático: liga quando um jogo da sua lista abre e devolve os ajustes quando ele fecha
- Microfone do headset ligado ou desligado no Windows
- Atalho de teclado para alternar entre ANC e transparência
- Aviso de bateria baixa, início com o Windows e aviso de versão nova
- Bateria e modos de ruído na bandeja do Windows
- Renomear e encontrar o headset
- Codec em uso e taxa real do som
- Escolha entre AAC e SBC no Windows
- Opções ocultas do headset (experimental)
- Em português, inglês e espanhol, com cor de destaque à escolha

## Instalar

1. Baixe o `.zip` em [Releases](../../releases/latest) e extraia a pasta.
2. Conecte o S40 ao Windows pelo Bluetooth.
3. Abra `S40.exe`.

O programa não tem assinatura digital, então o Windows pode mostrar um aviso do SmartScreen na primeira vez. Não precisa instalar o .NET.

Requer Windows 11 de 64 bits (x64).

## Bom saber

- O headset conversa com um app por vez. Feche o Haylou Sound se ele estiver aberto no PC.
- Fechar a janela deixa o app na bandeja. Para encerrar, use **Sair** no ícone.
- O bipe de "Encontrar" vai ficando alto.
- **Áudio espacial:** ligar desliga o LDAC, e o headset reconecta em alguns segundos.
- **LDAC:** o app liga o LDAC no headset, mas o driver de áudio do Windows não envia LDAC.
- **Administrador:** só é pedido para medir o codec, porque isso lê o tráfego do Bluetooth, para trocar entre AAC e SBC e para ligar ou desligar o microfone.
- **Trocar o codec** muda uma opção do driver do Windows (`BluetoothAacEnable`), vale para todos os fones do PC e desliga o Bluetooth por alguns segundos. Escolher AAC desfaz a mudança.
- Em SBC a taxa pode não aparecer, quando é o chip Bluetooth que codifica o som.
- **Microfone do headset:** quando um programa usa esse microfone, o Bluetooth passa para o modo de chamada e o som piora. Desligar no app evita isso, mas o microfone deixa de existir no Windows até você ligar de novo.
- **Opções ocultas:** existem no código do app original, mas ainda não sabemos como funcionam no S40, e ele já recusou algumas. O app não consegue desfazer a função dos botões.
- **Curva ilustrativa:** o headset não informa a curva das predefinições dele. Nelas, o desenho é só ilustrativo.
- **Versão nova:** o app consulta o GitHub uma vez por dia. Dá para desligar em "Ajustes do app".
- O app não atualiza o firmware nem restaura o padrão de fábrica.

Testado com um único S40, no Windows 11. Ainda falta testar no headset real: salvar um nome novo, o bipe de "Encontrar" e a função dos botões.

## Compilar

Com o SDK do .NET 10:

```
dotnet publish app -c Release -o programa
```

O protocolo do headset está em [docs/protocolo.md](docs/protocolo.md).

## Aviso

Projeto independente, sem ligação com a Haylou. Os nomes citados pertencem aos seus donos.
