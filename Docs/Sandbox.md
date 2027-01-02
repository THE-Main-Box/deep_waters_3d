# Sandbox • Nereida

Abra **Assets/Scenes/Sandbox.unity** e clique em **Play**. Outra opção é **Tools → Deep Waters → World Editor → Open Sandbox → Play sandbox**. A geração ocorre em runtime. O Console mostra seed, chunks, props e tempo de inicialização.

- Na cabine, mire no comando central e aperte **E**. Use **W/S** para avançar/recuar, **A/D** para deslocamento lateral, **Q/E** para girar e **Espaço/Ctrl esquerdo** para subir/descer. Solte para desacelerar pela resistência da água. Use o mouse no painel e segure o botão direito para olhar em volta.
- **Esc** libera o console. O Nereida está configurado para ping manual. Use **Ping** no painel do sonar.
- Pare o casco antes de sair pela Moonpool na popa. Na água, use **WASD**, **Espaço** para subir e **C** para descer.

Use **B** fora do console para abrir o [construtor em runtime](Construction.md#construção-no-sandbox).

## Experimentos

**Spawn & limits** seleciona Lagoon Sandbox. No Inspector, use **World Run** para o mundo, **Structure Spawn Point** para o veículo e **Player Spawn Point** para o jogador. Para nadar diretamente, desmarque Start Inside. Limpe Submarine para remover o veículo. O blueprint editável e os perfis ficam em **Assets/Blueprints/Sandbox**. Para outro mundo, selecione World profile e clique em **Assign profile**. Ajuste os dois spawns ao tamanho do mapa.

X/Z em metros desde o canto do mundo. Terrain Relative usa o fundo final mais Vertical Offset. Desmarcado, usa Y local mais o offset. Cabin Position indica os pés no Node interno. As marcas na Scene estimam a altura sem preview. **Generate** usa a seed do perfil, que pode diferir da sessão. Solid cria seis limites invisíveis. Open permite sair do mapa. A validação inicial permanece nos dois modos.

Os filtros de camada permitem desligar conteúdo habilitado pelo perfil. O terreno é necessário. Edite Lagoon Water para testar visibilidade. Em Play, use o menu de **World Run → Restart sandbox** ou **Stop sandbox**. Copie a seed registrada para Fixed Seed para repetir uma sessão aleatória. Se o spawn encontrar obstáculos, aumente o offset ou mude X/Z. A verificação do casco usa uma caixa conservadora.

## Texturas da lagoa

Em **Tools → Deep Waters → World Editor**, selecione **Lagoon** e abra **Surfaces → Procedural texture → Recipe**. As duas texturas usam seed `Coast`, resolução 128, frequência 7, contraste 1,4 e intensidade 0,85. Cores RGB de 0 a 1, alfa 1.

| Surface | Pattern | Dark | Light |
|---|---|---|---|
| Coral Sand | Sand | 0.31, 0.25, 0.16 | 0.92, 0.82, 0.57 |
| Basalt | Rock | 0.16, 0.21, 0.23 | 0.58, 0.63, 0.64 |

Use **Generate / refresh preview** e **Save texture asset**. Para mudar só as rochas, abra **Basalt matte.mat** em **Assets/Blueprints/Sandbox/Materials** e troque **Base Map**. A cor do material multiplica a textura. Use branco para conferir as cores originais. Para alterar também o chão, escolha **Basalt** em **Surface**, selecione a textura em **Saved or imported** e clique em **Apply to selected layer and material**. Aplique **Regenerate surfaces** no preview ou reinicie o Play. O perfil **Shelf** controla a mistura por inclinação e **Lagoon → Terrain Material** usa o material de Terrain Simple selecionado no perfil. O gerador compartilha esse material entre os chunks.

## Interação do jogador com líquidos

Em **Assets/Blueprints/Sandbox/Prefabs/Sandbox Diver.prefab**, abra uma cópia e selecione a raiz com Player Movement. Use **Add Component → Player Liquid Interaction** para gravar ajustes no prefab. Se o jogador já tiver Liquid Interaction Component e Player Movement, a sessão acrescenta o adaptador em execução quando ausente. Para testar sem salvar, desmarque Start Inside em Player Spawn Point, entre em Play e selecione o jogador gerado.

- **Can Swim** permite propulsão ativa. Desligue durante a natação para testar deriva. A gravidade, as colisões, a água e os eventos continuam. O jogador não recebe salto terrestre enquanto estiver sob os efeitos do líquido.
- **Swim Speed**, **Ascending Speed**, **Descending Speed** em m/s. Experimente 4, 3 e 2. Zero horizontal herda Max Speed. Zero vertical usa a velocidade horizontal antes do sprint. **Swim Acceleration** e **Swim Deceleration** em m/s², por exemplo 12 e 8. Zero herda os parâmetros do Movement Component. Os multiplicadores por eixo continuam ativos. **Idle Threshold** ignora entrada normalizada pequena, inicialmente 0,01.
- Em **Liquid Interaction Component**, Water Drag multiplica a resistência linear do líquido, 1 preserva o original e 0 remove a resistência ao fluxo. Float Effect Value Modifier soma empuxo em N. Comece em 0. Massa, volume e densidade continuam determinando a flutuação.
- Em Events, use **+**, escolha o objeto e o método. Por exemplo ligue **On Swim Started** e **On Swim Stopped** a GameObject.SetActive de uma luz filha, respectivamente verdadeiro e falso. Não desative o próprio jogador.

PlayerLiquidInteraction consulta o contato físico após a integração. IsInLiquid indica imersão detectada. CurrentLiquid e CurrentRegion identificam água e região. OnEnterLiquid e OnExitLiquid indicam mudança entre seco e molhado. OnLiquidChanged indica troca de Liquid durante imersão contínua. Uma mudança de região com o mesmo Liquid não repete entrada e saída. IsSwimming indica comando ativo autorizado. SwimVelocity é a velocidade física em m/s durante o comando, incluindo corrente e colisões. SwimDirection é sua direção normalizada. PlayerMovement.IsSwimming mantém o significado anterior de modo aquático. Use o novo componente para eventos de atividade.

Teste com W + Espaço, depois C e solte. Espere uma ativação por início de comando e uma parada ao soltar. Na cabine seca o contato exterior do casco não ativa natação. Consulte [física](LiquidPhysics.md) para ajustar os volumes.

## Orientação corporal opcional

Pré-requisito — jogador com Player Liquid Interaction e um modelo visual. O prefab Sandbox Diver original contém câmera e iluminação, sem corpo humano dedicado. Numa cópia, crie um filho vazio para o pivô visual, coloque o modelo sob ele e deixe a câmera, Dive light, equipamentos e CharacterController fora desse ramo. Para experimentar use um Capsule sem o CapsuleCollider sob o pivô.

Na raiz do jogador escolha **Add Component → Swim Body Orientation**. Atribua o pivô a **Visual Body Transform**. Um pivô com Camera, Collider, Rigidbody ou ItemHolderComponent é recusado na associação. Atribua apenas o ramo visual e não acrescente componentes físicos nele durante o jogo.

- **Enable Body Rotation** liga o acompanhamento. Ao desmarcar, a pose local inicial é restaurada.
- **Rotation Speed** 240°/s limita o giro ativo. **Idle Return Speed** 150°/s controla o retorno ao parar ou sair da água.
- **Movement Threshold** 0,15 m/s inicia a orientação. Uma vez em movimento, a faixa de saída cai para 70% para evitar alternância perto do limite.
- **Model Forward Axis** aponta na direção da cabeça durante o nado. **Model Up Axis** indica o dorso. Para um modelo vertical voltado a +Z use (0,1,0) e (0,0,−1). Para uma malha já horizontal voltada a +Z use (0,0,1) e (0,1,0). Os vetores não podem ser paralelos. Use **Rotation Offset** em graus para corrigir a pose de nado.

Teste na Scene View em Play. Nade para frente, suba e desça, combine W e Espaço e solte. O corpo acompanha a velocidade durante o comando, conserva a última direção horizontal perto da vertical e retorna à pose local inicial em repouso. A rotação física e a câmera permanecem independentes.

## Montar um cenário por componentes

**Sandbox** é a cena de testes. Em **Assets/Scenes/Sandbox.unity → Lagoon Sandbox** cada componente tem um papel próprio. Duplique a cena para experimentar.

1. **World Manager** contém o perfil. Com **World Run** presente, deixe Generate On Enable desligado para a geração ocorrer só uma vez. World Run fornece seed, camadas, limites e os comandos Restart sandbox e Stop sandbox. Pode operar sem os pontos de criação e sem o construtor. **Adapt Grid Sizes** aproxima resoluções inválidas para valores aceitos na cópia de runtime e registra um aviso. O Lagoon atual pede 130 e 79. Para prévia no World Editor use uma cópia com Resolution 129 e Alphamap Size 64.
2. **Structure Spawn Point** permite selecionar Submarine, Vessel, Static Structure e Max Speed. Deixe Submarine vazio para nadar. Para duas estruturas, adicione outro componente no mesmo objeto. Separe Vessel em X/Z e defina Interior Offset distinto, por exemplo (1000,0,0) m se houver espaço. Reserve distância suficiente para a geometria completa das cabines.
3. **Player Spawn Point** define Player Prefab, Player Id, Control, Swimmer e Cabin Source. Com Start Inside ligado, a posição dos pés é relativa ao Node interno escolhido. Para um segundo ator local de teste, adicione outro Player Spawn Point. Use o mesmo prefab, outro Player Id, Control **External**, Start Inside desligado e uma posição livre diferente. Use apenas um operador **Local**. External não recebe teclado, câmera ativa, HUD ou AudioListener próprios. Sem comandos externos ele fica sujeito à física.
4. **Runtime Builder** é opcional. Pilot e Dock devem apontar aos pontos de criação que o teste pode substituir. Desative o componente para testar apenas exploração. Deploy recria o par selecionado. O construtor pausa o relógio de toda a aplicação e deve ser usado em testes individuais.

Para experimentar fora do mundo gerado, instancie o jogador por [PlayerFactory](Architecture.md#composição-e-identidade). Não é necessário ter uma cena chamada Sandbox.

## Efeitos opcionais da câmera

Durante Play, selecione o filho **Main Camera** do jogador local e use **Add Component → Player Camera Effects**. Para persistir, faça isso numa cópia do prefab Sandbox Diver e atribua a cópia em Player Spawn Point. A câmera deve ser do tipo Game e Base do URP. Não é preciso editar o renderer.

- **General Settings → Effects Enabled** controla o conjunto. **Include Render Texture** é desligado por padrão. Deixe assim para evitar processar capturas dedicadas.
- Ligue **Film Grain**. Comece com Intensity 0,25, Response 0,8 e Grain Type Thin1. Os dois parâmetros contínuos vão de 0 a 1. Use padrões nativos, pois Custom exige uma textura que o componente não fornece. A animação é do URP. O componente ativa o pós-processamento durante a renderização dessa câmera, então outros efeitos de volumes já ativos podem aparecer.
- Ligue **Pixel Effect**. Pixel Size de 1 a 64 representa o lado aproximado dos blocos em pixels de renderização. 1 ignora o passe. Comece com 4. Smooth Filtering interpola a ampliação. A redução e a reconstrução usam duas operações de imagem e uma textura transitória do Render Graph antes do pós-processamento.
- Combine os dois, altere os valores em Play e compare com Effects Enabled desligado. Use o menu contextual **Restore effect defaults** para desligar ambos e restaurar os parâmetros.

HUD em overlay e IMGUI ficam fora do passe. Monitores e textos desenhados na geometria recebem o efeito junto com a imagem final. Não adicione o componente a câmeras de portal ou sonar. A legibilidade em cenas escuras, empilhamento de câmeras e o custo em hardware alvo precisam de teste visual.
