# Direção visual
Escolha do dono: WinUI 3 nativo, Acrylic, "bem bonito visualmente".

Leitura: painel de controle de um headset, para uma pessoa que mexe em som, em linguagem Windows 11 com acrílico. ENERGY 2 / RHYTHM 2 / MOTION 2.

- Foco da tela: a curva do EQ, de borda a borda. O app existe para mexer no som, então o som é o que se vê.
- Motivo próprio: a curva, grande e de borda a borda.
- Organização: equalizador no topo; abaixo, duas colunas com o mesmo alinhamento (ruído e som, codec e headset). Tudo de um assunto fica junto. Largura máxima no conteúdo, para o texto não se afastar do controle.
- Cor: um cobre só, do fio da bobina do alto-falante. A pessoa pode trocar; `Accent.cs` ajusta o tom até ter contraste de 4,5:1 nos dois temas. Fica na curva e no que está ligado.
- Fonte: Segoe UI Variable, a do Windows 11, para o app parecer parte do sistema.
- Acrylic: fundo da janela e barra de ruído. O resto fica sem vidro para o texto continuar legível.
- Listas em vez de cartões: são ajustes de uma linha, cartão só somaria moldura.
- Movimento: a curva desliza de um som para outro (mostra o que mudou) e o seletor de ruído desliza. Respeita a opção do Windows de desligar animações.
- Tema: segue o Windows.
- As quatro seções ficam numa grade só: títulos de cada par na mesma altura. Toda linha tem nome e uma descrição de uma linha, para os textos dos dois lados baterem.
- A curva fica sempre visível. Quando o headset não informa a curva, o desenho é ilustrativo, sem a linha do zero e sem as frequências, e o texto avisa isso. A janela acompanha a altura do conteúdo até a pessoa escolher um tamanho.
- Cada coisa se edita onde aparece: o nome do headset é o próprio botão de renomear.
- Hierarquia: o nome é o único título grande. Seções em negrito no tamanho do texto, como a Microsoft recomenda para ajustes.
- Grupos por espaço, sem caixas: 36 entre seções, linha só entre itens do mesmo grupo.
- Opção que depende de outra fica no lugar, desativada, dizendo quando funciona. Esconder faria a tela pular.
- Linhas têm nome de coisa à esquerda e valor ou ação à direita, com controles da mesma largura.
