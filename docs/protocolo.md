# Protocolo Haylou S40 (canal JL_SPP, serviço FD3D, RFCOMM 10)

Quadro: `AA BB CC | C0=pedido 00=resposta | comando | tamanho (2 bytes) | [resposta: status] | sequência | dados | DD EE FF`

## Visto na captura de 29/12/2026
- `02` + máscara `00 00 00 0F`: informações (nome, versão, bateria)
- `09` + máscara: lê um status
- `08` + `02 id valor`: muda uma opção
- `F2` / `F3`: grava / lê configuração
- `12`: envia curva de EQ em texto (tipo, ganho, frequência, Q)

## Confirmado com o usuário (checklist)

- Modo de ruído, opção `04` (comando `08`, dados `02 04 valor`):
  - ANC = `01` (depois o app lê a configuração `0B`, que respondeu `01 02`)
  - ANC adaptativo = `04`
  - Off = `00`
  - Transparência = `02`
- Força do ANC, configuração `0B` (grava `F2`, dados `04 00 0B 01 valor`; lê `F3`, dados `00 0B`). Ordem invertida em relação à tela:
  - nível 1 da tela = `02` (lido antes da mudança)
  - nível 2 da tela = `01`
  - nível 3 da tela = `00`
- Resistência a ruído do vento, opção `0C` (comando `08`, dados `02 0C valor`): desligado = `00`, ligado = `01`. Hipótese a confirmar: status de leitura `14`
- LDAC, opção `08` (comando `08`, dados `02 08 valor`): desligado = `00`, ligado = `01`. O headset aceita, reinicia a conexão e volta em uns 7 s
  - Leitura: comando `09` com máscara `00 01 00 00`, tipo `10`: `00` = desligado, `01` = ligado
- Nome: tipo `00` nas informações (texto)
- Gaming mode, opção `05` (comando `08`, dados `02 05 valor`): ligado = `01`, desligado = `00`
- Multipoint (dois aparelhos), opção `09` (comando `08`, dados `02 09 valor`): ligado = `01`, desligado = `00`
- Áudio espacial, opção `0A` (comando `08`, dados `02 0A valor`): estático = `01`, dinâmico = `00`, desligado = `02` (cena já em música; a cena não gerou mensagem própria)
- Cena do áudio espacial, opção `0B` (comando `08`, dados `02 0B valor`): corrida = `01`, música = `00`, filme = `02`
- Leitura de status (comando `09`, um bit por tipo). Relação observada com as opções; as marcadas (?) ainda são dedução:
  - tipo `12` = áudio espacial (era `02`, virou `01` ao escolher estático)
  - tipo `13` = cena (?), tipo `11` = multipoint (?), tipo `0B` = gaming mode (?), tipo `09` = modo de ruído (?), tipo `14` = vento (?)
- EQ atual: lê com `F3`, dados `00 07`; `F0 F0` aparece quando a última escolha foi uma curva enviada pelo comando `12` (?)
- Predefinições de EQ, configuração `07` (grava `F2`, dados `03 00 07 valor`):
  - Default = `00`
  - Baixo = `06`
  - Rock ("Rocha" no app) = `02`
  - Suave = `07`
  - Clássico = `03`

### Predefinições enviadas como curva
Comando `12`, dados: tamanho (2 bytes), tipo `01`, texto ASCII com 2 linhas. Cada linha: ganho, ganho, nº de bandas e, por banda, tipo, ganho (dB), frequência (Hz), Q. O papel de cada linha ainda não foi confirmado.

**Acústica melhorada**
```text
-2,-2,8,4,0,20,0.8,0,2,160,0.7,1,-7,330,0.6,1,-6,650,0.6,1,-1.5,800,1.4,1,-6,4500,3.0,1,-9,6700,1.3,1,-6,15000,0.8
0,0,7,4,0,20,0.8,1,-4.5,200,0.7,1,-10.5,590,0.9,1,-5,4500,3.0,1,-10,6700,1.3,1,-5,15000,0.8,1,-2,900,2.0
```

**Suave imersiva**
```text
-2,-2,8,4,0,20,0.8,1,-7,330,0.6,1,-6,650,0.6,1,-1.5,800,1.4,1,-7,4500,3.0,1,-11,6700,1.3,1,-7,15000,0.8,1,-4,70,0.8
0,0,9,4,0,20,0.8,1,-4.5,200,0.7,1,-10,590,0.9,1,-7,4500,2.0,1,-12,6700,1.3,1,-6,15000,0.8,1,-3,900,2.0,1,-9,90,0.8,1,-3,30,0.8
```

**Melhoria de graves**
```text
-5,-5,10,4,0,20,0.8,0,5,160,0.7,1,-7,330,0.6,1,-6,650,0.6,1,-1.5,800,1.4,1,-9,4500,1.5,1,-10,6700,1.3,1,-9,15000,0.8,1,-9,9500,1.0,1,-4,2000,0.8
0,0,9,4,0,20,0.8,1,-4.5,200,0.7,1,-13,590,0.9,1,-10,4500,1.5,1,-14,6700,1.3,1,-13,15000,0.8,1,-3,900,2.0,1,-7,9000,1.0,1,-4.5,2000,0.8
```

**Vozes puras**
```text
-3,-3,6,4,0,100,0.6,1,-4,110,0.8,1,2,2000,1.0,1,-2,750,1.8,1,-7,5500,1.8,3,0,8000,0.8
-5,-5,6,4,0,100,0.8,1,-1.5,800,1.4,1,-6,5000,3.5,1,-3,6700,1.3,3,0,8000,0.8,1,-4,220,2.0
```

### EQ personalizado (confirmado)
Usa o mesmo comando `12`. Nas duas linhas, idênticas: `0.0,0.0,10,` e, para cada barra, `1,ganho,frequência,1.0,` (com vírgula no final).
- Barras: 31, 62, 125, 250, 500, 1000, 2000, 4000, 8000, 16000 Hz
- Limite da tela: -6 a +6 dB, segundo o usuário
- Teste: +1 +2 +3 +4 +5 -1 -2 -3 -4 -5, recebido exatamente assim
- Formato da banda: tipo, ganho (dB), frequência (Hz), Q

### Encontrar fone
Configuração `09` (grava `F2`, dados `04 00 09 valor 03`): tocar = `01`. O `03` final deve ser o lado (os dois).
- Parar = `00`. O volume sobe sozinho no headset: nenhuma mensagem entre tocar (19:53:28) e parar (19:53:46).

### Renomear
Configuração `08` (grava `F2`, dados: tamanho do nome + 2, `00 08`, nome em texto). Ex.: `0A 00 08` + `Meu fone`.
- O app pede para reiniciar o headset e não envia comando de reinício.

## Achado no código do app (Haylou Sound 1.5.8, descompilado)
Nomes oficiais. O que não está em "Confirmado com o usuário" ainda NÃO foi testado no S40.
- Escrita `08` (id): 00 desligamento automático, 01 dois aparelhos (antigo), 02 EQ, 03 luz esportiva, 04 ruído, 05 jogo, 06 pausar ao tirar, 07 anti-vazamento, 08 LDAC, 09 multipoint, 0A espacial, 0B cena, 0C vento, 0D detecção de uso
- Leitura `09` (bit = tipo): 04 modo de trabalho, 05 desligamento automático, 09 ruído, 0A pausar ao tirar, 0B jogo, 0C EQ, 0E dois aparelhos, 0F anti-vazamento, 10 LDAC, 11 multipoint, 12 espacial, 13 cena, 14 vento, 15 detecção de uso, 16 estado de uso
- Leitura `02` (bit = tipo): 00 nome, 01 versão, 02 bateria, 03 versão do protocolo, 04 VID/PID, 05 série, 06 país, 07 conexão, 08 update obrigatório, 09 uboot, 0A várias baterias, 0B codec de voz, 0C espera, 0D tecla de função
- Configurações `F2`/`F3`: 01 frequência de áudio, 02 botões, 03 atender sozinho, 04 multiponto, 05/06 encaixe, 07 EQ, 08 nome, 09 encontrar, 0A troca de ruído, 0B força do ANC, 0C antiperda, 0F sono, 10 dois aparelhos
- EQ numérico: 0 default, 1 vocal, 2 rock, 3 clássico, 4 pop, 5 grave, 6 subgrave, 7 suave, 8 personalizado, 9 externo
- Ruído: 0 normal, 1 ANC, 2 transparência, 3 antivento, 4 automático
- Firmware: `POST app/device/getDeviceVersion`

## Leitura direta do Windows (29/12/2026, sem o Haylou Sound): FUNCIONA
Socket RFCOMM, serviço `0000fd3d-0000-1000-8000-00805f9b34fb`, sem autenticação nem driver. Só uma conexão por vez no canal.
- Bateram com a tela: nome, bateria 70, ANC=1, jogo=0, LDAC=1, multipoint=0, espacial=2, cena=0, vento=1, força=0 (nível 3)
- Ocultos com valor diferente de zero: desligamento automático (05)=1, pausar ao tirar (0A)=1, EQ (0C)=5
- Responderam 0: detecção de uso (15), modo sono, antiperda, dois aparelhos antigo. Responder não prova que o S40 suporta.
- Estado de uso (16): resposta vazia. Botões (config 02): 00 00 00

## Escrita direta do Windows (29/12/2026): FUNCIONA
`08` + `02 04 02` (transparência) e `02 04 01` (ANC): status 00, leitura `09` tipo 09 acompanhou (02, depois 01) e o usuário ouviu a troca.

## Testado pelo nosso app (29/12/2026)
- Recusados pelo S40: desligamento automático (00) e pausar ao tirar (06). Os status existem, mas não mudam.
- EQ numérico 1, 4, 5 e 9 (vocal, pop, grave, externo): sem efeito, a leitura continua `F0 F0`.
- Ligar dois aparelhos (09) desliga o LDAC. Os dois reiniciam a conexão, uns 4 s.
- As curvas das predefinições numéricas (rock, clássico, baixo, suave) não existem no app original, só no headset. As 4 curvas prontas também não estão no APK; devem vir de `app/sound_market/page`.
- Tipos de filtro do EQ (EqItemType): 0 low shelf, 1 pico, 2 high shelf, 3 passa-baixa, 4 passa-alta.

## Opções ocultas (formatos do app original, 29/12/2026)
- Desligamento automático (`08` id 00): 1 = 30 min, 2 = 1 h, 6 = 3 h, 10 = 5 h, 255 = nunca. O S40 lê 1.
- Modo sono (config 0F) e atender sozinho (config 03): 0 ou 1. O S40 lê 0 no sono; no atender, um valor fora desses.
- Botões (config 02): toque (1 duplo, 2 triplo, 3 longo), função esquerda, função direita. Funções: 0 assistente, 1 tocar/pausar, 2 anterior, 3 próxima, 4 volume +, 5 volume -, 6 ruído, 7 modo jogo, 255 nenhuma. Escrita NÃO testada no S40.
- Anti-vazamento (`08` id 07): recusado pelo S40, continua 0.
- Modo jogo e LDAC ficam ligados ao mesmo tempo no S40.
- Detecção de uso (`08` id 0D): recusada pelo S40, continua 0. O estado de uso (`09` tipo 16) responde vazio.
- Áudio espacial com LDAC ligado: o primeiro pedido só desliga o LDAC e reinicia a conexão (uns 3 s); é preciso pedir de novo.
- Não há outros ajustes de áudio espacial no app original: só modo e cena.
- Áudio espacial de ouvido, em um S40 (impressão de uma pessoa): no dinâmico, as três cenas seguem a cabeça e recentralizam rápido quando ela para, o que indica giroscópio. Música é mais aguda e espalhada que filme. Ao virar de costas, o som fica atrás. Corrida soa como música e dá uma falha em movimento muito rápido.

## Gesto da concha direita
Cobrir a concha direita com a mão ou um dedo abaixa o som e liga a transparência (relato de uma pessoa com um S40). É do próprio headset: o app original não tem ajuste para isso.

## Atualização de firmware (JieLi OTA)
Lido do app original e, onde indicado, do headset. Nenhuma gravação foi feita pelo nosso app até agora.
- Servidor: `POST https://morefitapphk.haylou.com/app/device/getDeviceVersion`, JSON com deviceId, projectNo `S4001`, versionNo e originVersionNo no formato `V1.0.3.0`. Com deviceId vazio ele responde a versão mais recente; com um valor qualquer responde que já está atualizado. Código 800001004 = já é a mais recente.
- Canal: porta serial do Bluetooth (UUID 1101), fora do canal FD3D. Bateria mínima pedida pelo app original: 50%.
- Quadro: `FE DC BA`, tipo (0x80 pedido, 0x40 quer resposta), comando, tamanho (2), situação (só na resposta), número, dados, `EF`.
- Antes dos comandos há uma autenticação nos dois sentidos (E1 do Bluetooth, SAFER+). O primeiro comando depois dela costuma ficar sem resposta: reenviar.
- `03` informações. Lido do S40: tipo 8 = `01 00 01`, ou seja, backup duplo: ele grava na cópia parada e só troca depois de conferir.
- `E1` pedaço do arquivo que ele quer ver (lido do S40: 0 e 0, então `E2` leva só `01`). `E2` pode atualizar? 0 sim, 1 bateria fraca, 2 arquivo, 3 mesma versão, 6 já atualizando, 7 dois aparelhos.
- `E3` entra no modo de atualização. A partir daí o headset pede: `E8` tamanho total, `E5` bloco (posição 4, tamanho 2). `E5` com 0 e 0 = terminou.
- `E6` resultado: 0 certo, 128 falta uma etapa (repetir `E3`), 1 a 9 erro. `E7` com `00` reinicia. `E4` cancela.
