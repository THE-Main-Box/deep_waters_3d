# Construção, objetos físicos e passagens

Abra as cenas em `Assets/Scenes` e pressione Play. Use o círculo à direita dos campos de referência para escolher objetos sem arrastá-los.

## PhysicsGrabTest

Aponte para uma caixa. Segure o botão direito com as mãos livres ou o central, ajuste a distância com a roda, gire com Shift e movimento do mouse e solte o botão central para liberar. E continua reservado para interação. Os botões direito e esquerdo continuam com o item. O HUD de PlayerGrabController permite desligar mira e instruções separadamente.

No jogador, use PlayerInputReader, PlayerGrabController, PhysicsGrabComponent e SpatialEntity. Aponte Grab Origin para a câmera. Grab e GrabDistance estão no mapa Player. A rotação reutiliza ItemModifier. Para outro manipulador use TryGrab, AdjustHoldDistance, SetRotationMode, RotateGrabbedObject e Release diretamente. A força e o torque amortecidos são limitados no passo físico. Grab At Hit Point desloca a aplicação para o contato. Não há vínculo de parentesco com a câmera. Corpos muito rápidos ainda dependem da detecção de colisão da Unity.

No ModelSet, habilite Physical e Grabbable no tipo de Prop, informe massa em kg e volume em m³. Prefira prefabs com colliders filhos sem outro Rigidbody. Em objetos avulsos use Rigidbody, collider, SpatialEntity e Grabbable. Para flutuar adicione LiquidInteractionComponent. StructuralHull impede agarrar o casco. O espaço determina a contribuição de carga ao submarino. Agarrar não transfere a propriedade do objeto.

## ConstructionTest

1. Abra **Tools → Deep Waters → Construction** e escolha uma cópia de Nereida. Selecione Node e andar. Escolha um tipo no catálogo para colocar ou uma instância na hierarquia para editar. Botão direito ou Escape cancela. Use o botão central para pan, Shift com o central para órbita, roda para zoom e F para enquadrar.
2. Use W/E/R para mover, girar e escalar Props, Ctrl+D para duplicar e Delete ou Backspace para excluir. O modo de centro usa a mira da viewport. Os filtros de andar, teto e paredes são de preview.
3. Selecione uma célula. Interior e Exterior são independentes. Automatic usa a vizinhança e as conexões existentes. Andares adjacentes continuam separados até abertura explícita. Open remove a face e Closed fecha. Uma divisória compartilhada usa um único registro. Para recorte parcial ajuste centro, dimensões, margem e giro de 90 graus, confira o preview e confirme. Os segmentos restantes têm colliders de caixa. Mesh de prefab personalizada exige variante própria.
4. Adicione um anchor à face ou livre. Ajuste posição, orientação e tamanho. Escolha o outro endpoint na lista e conecte. Use Undo/Redo para desfazer ou refazer. Apply transfere as alterações ao asset, Revert descarta a edição temporária e Save Blueprint grava em disco.
5. Na cena use StructureComponent com o blueprint e origens distintas, sem escala. Para a física externa adicione SubmarineComponent. Mantenha o interior afastado da geometria externa. O casco usa volumes de deslocamento separados das paredes de colisão.

## PortalTest

Use PortalComponent em cada ponta com referências Destination recíprocas e tamanhos iguais. Source Space vazio significa mundo exterior. No interior use a mesma raiz do Node que identifica o espaço da SpatialEntity. Escala global unitária, X largura, Y altura e +Z voltado para quem se aproxima. Gire o conjunto para passagens horizontais ou inclinadas. Para permitir somente A → B desmarque Bidirectional em A e mantenha marcado em B. Teste Toggle passage no menu do componente durante Play.

Automatic cruza ao passar de +Z para −Z, Interaction exige interação e Disabled bloqueia a passagem. Render Mode é independente. O segmento usa os referenciais anterior e atual e o ponto de vista do jogador ou centro do corpo. Require Full Fit projeta os limites do corpo na abertura. A verificação conservadora de ocupação pode rejeitar uma passagem estreita. Traversal Buffer exige afastamento antes do retorno. A entidade agarrada é liberada na mudança de espaço e precisa atravessar por conta própria.

A transformação usa a rotação de destino, meia volta em Y local e inversa da orientação de entrada. A meia volta alinha entrada e saída com normais apontando para o lado acessível. A velocidade no ponto de entrada é subtraída antes da rotação e a do destino somada depois. O giro relativo segue a mesma regra. PlayerLook atualiza a orientação e MovementComponent recebe a velocidade. O controlador permanece vertical. A mudança de espaço atualiza os contatos de líquido.

### Imagem em URP

Adicione PortalRenderer à câmera principal. Deixe Render Only When Visible ligado. A abertura retangular é recortada pelos seis planos da câmera antes de renderizar. A distância usa o ponto mais próximo da abertura. O limite de câmeras (duas por padrão) controla a reutilização sequencial. Cada abertura visível elegível recebe uma textura própria, inclusive quando há mais aberturas que câmeras. O custo cresce com o número de aberturas em tela. A largura máxima padrão é 768 pixels, escala 0,75. Render Update Rate limita somente vistas estacionárias. Use zero para atualizar também objetos em movimento no destino a cada quadro. Movimento da câmera, mudança de projeção ou de qualquer ponta atualiza a imagem imediatamente. Uma abertura dentro da tela mas totalmente atrás de outra parede ainda pode consumir uma vaga. O teste de profundidade impede sua sobreposição à parede.

A câmera auxiliar transforma o ponto de vista pela mesma passagem, aplica recorte oblíquo e reutiliza uma textura. O quad recebe a imagem em coordenadas de tela somente na câmera observadora. LiquidCamera considera o plano de entrada para limitar o percurso no destino. Não coloque PortalRenderer na câmera do sonar. Use Destination Culling Mask e separe as origens fisicamente. A filtragem de interiores conhecidos não isola geometria arbitrária da mesma cena. Não há recursão nem cópia visual de objetos parcialmente atravessados. O corte de materiais arbitrários permanece desativado para evitar duplicação visual sem isolamento garantido.

## Moonpool em várias tiles

1. Em **Tools → Deep Waters → Construction → Edit**, escolha uma tile de canto e clique em **Add moonpool** ou **Edit moonpool**. Use **Top** e clique no canto oposto na Scene View ou ajuste **First tile X / Z** e **Tiles X / Z**. A primeira coordenada numérica é o canto de menor X e Z. A seleção por clique pode crescer em qualquer sentido a partir da peça selecionada.
2. Use tiles procedurais já construídas, no mesmo andar, sem peça abaixo e sem paredes entre elas. O contorno verde indica uma área válida. Vermelho indica uma restrição descrita no painel. Cada área retangular independente corresponde a uma piscina, com uma região de líquido, uma superfície e dois portais.
3. **Opening X / Z (m)** é o tamanho total da abertura. Por exemplo, numa grade de 4 m uma abertura de 2 × 2 m em uma tile passa para 6 × 6 m em quatro tiles (2 × 2). A borda de 1 m continua apenas no perímetro. **Minimum rim** define o mínimo permitido. Revise manualmente **Connected water m³** para ajustar o desconto de deslocamento após redimensionar.
4. **Deck height (m)** em zero usa o piso existente, sem gerar plataforma elevada. **Water level (m)** em zero alinha a superfície de repouso ao piso. **Flush with floor** zera os dois. Novas piscinas começam assim. Piscinas salvas preservam suas alturas. Ondulações ainda podem ultrapassar o nível de repouso.
5. **Apply moonpool** substitui os recortes inferiores de toda a área. **Save Blueprint** persiste. Editar a piscina preserva o par e suas configurações. Remover uma peça de suporte remove a piscina inteira após confirmação. A remoção restaura as faces inferiores para Automatic, sem recuperar recortes personalizados anteriores.

## MoonpoolTest

Escolha uma célula sem vizinho abaixo e configure Moonpool no editor. Selecione Water, ajuste abertura XZ, altura da plataforma, borda e nível da água em metros a partir do piso. Confirme para gerar o par de anchors e os recortes inferiores. Reserve espaço para o controlador e mantenha a plataforma próxima da linha d'água. Um Node aceita várias piscinas retangulares. Flooded Volume desconta em m³ o volume comunicado com o exterior. A água não entra como carga. MoonpoolComponent.SetLevel altera o nível local, sem simular pressão ou inundação. O sensor se estende um metro abaixo do piso para a transição.

Na cena nade para cima sob o casco, saia lateralmente na plataforma e volte pelo centro. Para testar o casco livre desmarque Anchored antes de Play. A caixa deve cruzar por conta própria. Compare massa e centro de massa antes e depois. Use o Inspector para verificar Local water no interior e Region no oceano.

## Validação e limites

A suíte de Edit Mode foi executada em uma cópia isolada com Unity 6000.5.10f1, sem o pacote de assistência de IA. Passaram 125 de 125 testes do projeto. PassageTests cobre casos de seleção, força de gravidade restaurada, recorte e bordas, conectividade, referenciais, saída bloqueada e composição da piscina. Em Play Mode, as capturas frontal, lateral, inclinada e submersa mostraram a imagem do destino. Ao virar para fora das aberturas o contador ficou em 68, com zero vistas ativas. Isso mede submissões, não o custo de GPU. Ensaios dirigidos anteriores de natação e carga usaram comandos de movimento e velocidade por código. Não substituem um percurso manual com teclado e mouse. Ainda é necessário conferir o fluxo completo do editor, materiais personalizados, objetos muito rápidos e transições com o casco em movimento.

Na repetição final, o contador permaneceu em 66 fora do campo de visão. No PhysicsGrabTest a mira horizontal inicial passou acima da carga. Apontando ao centro da caixa de 6 kg por código, TryGrab retornou true. Com distância de 1,5 m o giro chegou a 59,56° para um comando de 60°. Ao afastar o alvo para 3,5 m, a caixa ficou em Z = −2,35 diante da parede em Z = −2. Após Release, a gravidade estava ativa.

### Diagnóstico de imagem na MoonpoolTest

LiquidCamera cria em execução seu próprio material com o shader DeepWatersLiquid em Resources. Não é necessário atribuir material ao jogador ou à passagem. A câmera principal usa o espaço da SpatialEntity. A auxiliar usa o destino. A passagem escreve profundidade também no pré-passe DepthOnly da URP para limitar o caminho óptico do observador. Com projeção oblíqua, pixels de céu usam a direção obtida no plano próximo para evitar reconstruir uma posição atrás da câmera.

No teste de reutilização, com uma câmera auxiliar e limite de 1 Hz em repouso, quatro aberturas ficaram elegíveis simultaneamente. Ao virar de costas, a contagem de renderizações ficou em 28. O teste não mede fluidez percebida ou tempo de GPU.

### Continuidade da câmera e fundo da MoonpoolTest

Em passagens automáticas bidirecionais, a câmera do jogador atravessa na posição calculada pela mesma transformação usada para desenhar a vista. O centro da cápsula é reconstruído a partir da posição dos olhos, mantendo a cápsula vertical. Exit Offset continua aplicável aos corpos físicos e às travessias que exigem afastamento da saída. PlayerLook preserva a rotação completa na passagem e retorna ao horizonte em Portal Level Time (0,3 s por padrão, zero para nivelar imediatamente). O jogador continua controlando a direção durante esse ajuste. A transferência física continua instantânea.

Na MoonpoolTest, o fundo e a região de água foram ampliados para 128 × 128 m. A água vai de −12 a +5 m. O topo do piso permanece em −11 m. Evite fazer o limite inferior da região coincidir com a superfície visível do piso. A precisão da reconstrução de profundidade pode alternar a classificação de pixels entre dentro e fora da água. O horizonte do céu também pode aparecer através das bordas de volumes pequenos. A grade local de ondas passou de 65² para 129² amostras para manter o espaçamento em 1 m nesta cena.

A suíte de Edit Mode passou em 128 de 128 casos, incluindo três verificações de posição e rotação da câmera na chegada (vertical, inclinada com rotação lateral e horizontal). Essas verificações comparam a pose de chegada à projeção esperada no instante da transferência.

## Atalhos de edição de passagens

Em **Tools → Deep Waters → Construction**, selecione uma Part existente pela hierarquia e saia do modo de colocação.

- **Recorte retangular**. Clique no nome da face em Interior ou Exterior, por exemplo Down. Use **Add cut • rectangular opening**, defina Offset, Width / height e Minimum rim em metros e clique em **Confirm opening**. Use **Edit cut** para ajustar ou **Remove opening** para fechar. Cada lado tem seu próprio recorte. No piso, os dois valores correspondem a X e Z. Para prefabs personalizados a abertura precisa existir no modelo.
- **Portal seco**. Use **Cut both sides + create portal pair** para criar o par automaticamente. Para criar apenas uma ponta, confirme o recorte e clique em **Place portal anchor on face**. Repita no destino do mesmo Node com dimensões iguais e use **Connect →** na lista. A normal aponta para o lado de aproximação. Selecione a ponta pelo ponto ciano na extremidade da normal ou pela lista **Portal anchors**. W e E manipulam posição e rotação. Clique novamente na lista ou use Escape para desselecionar.
- **Apagar**. Com o ponto selecionado e fora de campos de texto, use Delete, Backspace ou **Delete anchor**. O outro ponto fica desconectado e o recorte é preservado. **Disconnect** conserva os dois pontos.
- **Moonpool**. Selecione uma Part procedural sem vizinho inferior. **Add moonpool** cria os dois recortes e o par de portais junto com o poço ao confirmar **Apply moonpool**. Uma célula livre cria outra piscina. Duplicate moonpool cria um rascunho independente. Selecione uma ponta e use **Edit moonpool** para ajustar posição do poço pela célula, dimensões e nível. Para mover altere First tile e Floor. **Delete moonpool** pede confirmação antes de remover o par, a água e a plataforma e restaurar o piso. Para apenas suspender a passagem, desmarque Open.

Use Undo e Redo no rascunho. **Save Blueprint** aplica e grava as alterações.

## Permissões de passagem

No editor de construção, **Allow return** em A libera a saída de B para A. Desmarcar nas duas pontas impede qualquer travessia, mesmo com Open e Automatic. Use **Allow travel both ways** no aviso para reabilitar as duas permissões. Para uma janela use Traversal Disabled e View through RenderTexture. Salve o rascunho antes de entrar em Play.

Na câmera, **PortalRenderer → Register Character** registra em execução o CharacterController pai como SpatialEntity se ainda não houver uma. Desative para uma câmera somente de observação. O sistema utiliza os recortes dos dois lados e testa as dimensões da cápsula inteira. Na abertura lateral de 2,4 m, mantenha o centro da cápsula de 1,8 m a até 30 cm do centro vertical do vão. A câmera fica acima desse centro. A moonpool é acessada por baixo.

A visão através de água usa absorção, tint e neblina até o portal. A iluminação por profundidade do ambiente de origem não deve ser reaplicada às paredes do destino. Com água ativa, a câmera recompõe a imagem sobre as aberturas visíveis por teste de igualdade de profundidade, reutilizando a textura já renderizada. Isso custa um desenho adicional por abertura, sem repetir a renderização da câmera do destino.

### Bordas e perspectiva

Mantenha **Require Full Fit** nas duas pontas. O teste projeta os limites físicos nos eixos da abertura, incluindo na interseção do segmento entre quadros. Uma varredura de caixa testa o percurso de saída. Uma cápsula parcialmente imersa permanece limitada pelo contorno mesmo quando já pode retornar. A aproximação por caixa pode recusar passagens estreitas ou inclinadas. Para corpos muito rápidos em paredes fora do portal, configure também a detecção contínua do Rigidbody.

O recorte oblíquo substitui só a linha de profundidade da projeção do observador. A câmera virtual preserva a perspectiva e usa o plano do destino. A superfície e o passe de transmissão usam o mesmo teste de profundidade junto ao plano próximo. O cálculo de visibilidade continua limitado ao campo de visão.

## Permanência no limite de uma passagem

SpatialEntity acompanha um único portal enquanto a cápsula ocupa parcialmente a abertura. O limite lateral é o semitamanho da abertura menos a projeção do corpo sobre cada eixo do portal. Ao pressionar uma borda, ConstrainRim corrige apenas a componente excedente e corta a velocidade relativa que empurrava para fora. O jogador pode deslizar, subir ou recuar. O contato local conserva o CharacterController ativo. Ao emergir, a tolerância normal de contato usa o skinWidth já configurado no controlador.

Em uma passagem automática bidirecional o olho precisa avançar 2 mm além do plano para trocar de espaço. A projeção usa o mesmo retângulo para visibilidade e desenho durante essa transição. Recuar atravessando o plano da saída permite retornar antes de percorrer traversalBuffer. A trava de LastExit continua valendo para chamadas diretas, interação e carga física. Bloqueios de destino e validações de tamanho continuam ativos.

Para reproduzir, mantenha a cápsula junto a uma lateral, pare o olho no plano, pressione a lateral enquanto se move para a frente e depois recue poucos centímetros. Repita na Moonpool, deixando os pés roçarem o piso. Verifique que há uma troca por travessia e que a câmera não pisca ao olhar de lado. PassageTests.PlayerCanRestOnRimSlideAndReverseWithoutLeavingBuffer verifica a lógica em passos sintéticos. Ele não substitui a inspeção visual em Play Mode.

### Porta comandada por botão

1. Em Tools → Deep Waters → Construction, selecione a Part que contém a parede em Edit. Em Faces & openings, escolha a face, Add cut • rectangular opening e ajuste Offset, Width / height e Minimum rim. Use Cut both sides + create portal pair. Um anchor livre na mesma posição impede criar o par. Remova apenas o anchor livre com Delete anchor se optar por substituí-lo.
2. Selecione a Prop Door em Edit. Em Devices, escolha em Portal a ponta Interior do mesmo Node. A opção Independent movimenta apenas o painel. Um vínculo com uma ponta sem destino impede a abertura. Configure Open como estado inicial da porta e deixe Locked desligado para o teste.
3. Em Wiring conecte Button.Pressed a Door.Open com Toggle. Active representa disponibilidade do dispositivo. Use Apply e Save Blueprint. Em Play, mire o botão e pressione E. A porta controla o estado das duas pontas. O fechamento pode ser recusado por ocupação.
4. Para diagnosticar uma cena, verifique se o mesmo Player contém PlayerInputReader, InteractionComponent com Interaction Origin na câmera, PlayerInteractionController e InteractionHUD. O primeiro sólido atingido dentro do alcance determina o alvo.

## Contato nas aberturas

`PassageContact` compartilha um PhysicsMaterial com atritos estático e dinâmico e restituição em zero. Ambos os modos de combinação são Minimum. Recebem esse material o bloqueio de PortalComponent, os segmentos que contornam os recortes parciais e o painel de StructureDoorComponent. Pisos comuns, triggers de deslocamento, plataformas, cápsula do jogador e colisores arbitrários de prefabs conservam os materiais anteriores.

O jogador do Sandbox usa CharacterController com material padrão. MovementComponent projeta a velocidade na tangente. Se a passagem for recusada, SpatialEntity devolve somente a componente normal do deslocamento ao lado de origem. Materiais de Rigidbody personalizados com modo Maximum podem prevalecer sobre Minimum. Ao testar outra cápsula, confira largura e altura livres, skin width e o encaixe exigido pelo portal.
