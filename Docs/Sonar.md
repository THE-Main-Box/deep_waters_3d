# Sonar de Deep Waters

## Sonar equipado no Player

Na SampleScene, selecione a instância **Portable Sonar** sob o Player. Para montar outra instância, siga [Itens equipados e interação](Items.md). SonarItem ativa aquisição e HUD ao equipar e interrompe ambos ao sair. O botão direito emite, Shift esquerdo + direito força o modo direcional uma vez e o esquerdo alterna a vista. Soltar o botão mantém a onda. Se Directional Ping já estiver ativo, os dois comandos emitem na mesma direção.

1. Em **Sonar Component → Data** ajuste **Range**. Experimente 150 m, 2048 direções, 128 por frame e **Propagation Speed** de 60 m/s. São 16 frames de coleta e 2,5 s para a frente alcançar o limite. Desmarque **Clear Memory On Ping** para acumular o mapa.
2. No círculo de **Ping Origin**, selecione na aba de cena o ponto físico de emissão. Para mirar com o olhar, escolha a câmera em **Direction Reference** e use **Origin Forward**. Sem referência vale a pose do componente. Comece com Local Direction (0,0,1), Emission Angle 60.
3. Em **Data → Ping visual**, ligue Show Ping Visual se quiser ver a onda sobre superfícies opacas. A câmera deve ser base URP com Universal Additional Camera Data e Render Graph. O componente visual é adicionado em execução sob demanda. Para limitar a uma câmera, use Add Component → Spatial Reveal Component e selecione Target Camera pelo círculo.
4. Em **Sonar Renderer → Visual**, escolha Show Ping Ring e abra **Paleta de detecção do mapa**. Configure Terrain, Static Object, Movable Object, Entity, Unknown e Player. As cores existentes do mapa são migradas com ganho e opacidade 1. Em **Sonar HUD**, ajuste Render Resolution e Size.
5. Entre no jogo. Direito dispara o ping, Shift esquerdo + direito força o cone uma vez, esquerdo alterna a vista. Os efeitos não precisam estar ligados para detectar. O equipamento continua recebendo as ações de [Itens](Items.md).

## Controle independente da aparência

- **Sonar Component → Data → Ping visual → Paleta de detecção no mundo** colore os impactos classificados apenas durante a passagem da frente. Use Detection Palette ativa essas cores. Desligue para usar Ping Color em toda a onda.
- **Sonar Renderer → Visual → Paleta de detecção do mapa** controla os pontos e o jogador.
- **Show Ping Sphere** desenha a esfera translúcida na vista Spatial pela interseção dos raios da câmera virtual com a esfera do ping. O cone mostra só a seção emitida. Sphere Opacity escala a opacidade. Cor, intensidade e fades são os do anel. A esfera representa o alcance nominal no mapa 3D, sem alterar a cena ou gerar novos impactos.


| Onde | Ajustes e unidades |
|---|---|
| Sonar Component → Data → Ping visual (API Data.Reveal) | Show Ping Visual habilita somente a onda sobre a cena. Ping Intensity é o ganho RGB. Wave Thickness é a largura da frente em metros |
| Ping visual → Ping Palette | Ping Color e Ping Opacity multiplicam seus alphas uma vez. A frente soma luz à cena sem encobrir a superfície. Wave Edge Softness suaviza a borda de chegada de 0 até metade da largura. Wave Falloff controla a queda radial do brilho |
| Sonar Renderer → Visual → Anel animado do ping | Show Ping Ring, Ring Color, Ring Intensity e Ring Opacity independem da onda. Ring Thickness em pixels da textura. Ring Edge Softness de 0 (duro) a 1 (suave) |
| Visual → Show Range Rings | Círculos métricos fixos separados por Range Ring Interval em metros. Independentes do anel animado e de Show Grid |

**Tempo.** Propagation Speed em m/s sincroniza onda, anel e aparecimento dos pontos. A grade registra imediatamente cada impacto. Pontos e rótulos aguardam a chegada da frente pela distância 3D desde a origem capturada, mesmo com os efeitos ocultos. Um raio processado tarde aparece na coleta. A vida na memória conta desde a detecção, então configure as vidas acima de Range / Propagation Speed para exibir até os ecos distantes. A onda termina quando a borda traseira passa por Range, após (Range + Wave Thickness) / Propagation Speed segundos. Nenhum fragmento além de Range é iluminado. Anel e esfera usam o mesmo início, origem, velocidade e fim da onda. O raio nominal para em Range enquanto a borda traseira termina de passar. Não há iluminação persistente na região já percorrida. A onda só aparece quando a frente cruza a profundidade visível de um setor com impacto processado. Setores pendentes podem perder a frente se o orçamento for baixo. O anel representa o alcance nominal, inclusive onde não há superfícies. Ele é projetado no radar XZ, com origem mundial fixa e silhueta horizontal do cone quando direcional.

**Transições.** Em Data → Ping visual, Ease In e Ease Out (segundos) usam SmoothStep na opacidade. CurrentPing fornece o mesmo raio, início, fim e envelope para onda, anel e esfera. O avanço permanece em metros por segundo para coincidir com os ecos. Cada zero elimina apenas aquela transição. Se a soma ultrapassar a duração, os tempos são reduzidos na mesma proporção. Show Ping Ring e Show Ping Sphere controlam cada vista. Tempos negativos ou não finitos viram zero. Velocidade e largura da onda têm mínimo de 0,01. Um ping novo substitui a animação anterior. CancelPing encerra os efeitos, ClearMemory remove apenas os pontos.

**Composição.** Brilho multiplica RGB. Alpha da cor × opacidade define a cobertura base, seguida do fade. Valores acima de 1 são aceitos no brilho. Cores saturadas podem atingir o branco ou o limite de um canal em LDR. Não é necessário Bloom. A animação é desenhada atrás dos ecos e o indicador Player sobre eles.

## Pontos e paleta

As regras abaixo atuam na renderização dos dados existentes.

1. O RGB de cada classe recebe Intensity individual e, para ecos, o ganho global. O alpha da classe recebe Opacity individual. A opacidade geral multiplica o alpha do eco e a força de detecção multiplica seu RGB. Player tem aparência própria.
2. Fade Over Time habilita Point Fade In Duration e Point Fade Out Duration em segundos, ajustados à vida da categoria. Zero desliga a transição. A expiração continua a cargo da grade mesmo com ambos desligados.
3. Fade By Horizontal Distance, Fade By Spatial Distance e Fade By Altitude são independentes. Cada fator é 1 menos a distância XZ, XYZ ou altura absoluta relativa dividida por Range, limitado entre zero e um. O produto tem piso Minimum Spatial Opacity. O filtro de altitude aplica seu corte ou atenuação depois desse piso. Nada disso modifica o eco.
4. A aparência é atualizada na próxima renderização sem novas consultas físicas. As APIs abaixo substituem dados apenas no renderer chamado, mesmo se dois equipamentos compartilharem a configuração. ResetCategoryVisualData restaura a leitura do Inspector.

```csharp
// display é o SonarRenderer do equipamento.
display.SetCategoryColor(SonarCategory.Terrain, new Color(0.1f, 0.5f, 1f, 1f));
display.SetCategoryOpacity(SonarCategory.Terrain, 0.65f);
display.SetCategoryIntensity(SonarCategory.Terrain, 0.7f);
display.SetCategoryVisualData(SonarCategory.Entity,
    new SonarCategoryVisualData(Color.red, opacity: 1f, intensity: 1.5f));
var player = display.GetCategoryVisualData(SonarCategory.Player);
display.ResetCategoryVisualData(SonarCategory.Unknown);

// Detecção silenciosa com ecos visíveis.
sensor.Data.Reveal.ShowPingVisual = false;
display.Visual.ShowPingRing = false;
sensor.Ping();
```

Exemplo de exploração com anel azul e onda branca. Use Range 60 m, Propagation Speed 30 m/s, transições de entrada 0,05 s e saída 0,2 s. Para ver apenas o anel, desligue Show Ping Visual. Para manter pontos entre pings, desmarque Clear Memory On Ping.

## Teste independente, sem arrastar referências

1. Na Hierarchy, selecione a raiz da entidade observada. Use um objeto que tenha chão e paredes com colliders a menos de 30 m. Não precisa de Rigidbody, câmera própria ou scripts do Player.
2. No Inspector, use **Add Component** e procure, nesta ordem, **Sonar Component**, **Sonar Renderer**, **Sonar HUD** e **Sonar Test Controls**. Todos ficam no mesmo GameObject. Para medir um NPC sem mostrar um mapa, basta o primeiro.
3. Mantenha Detection Mask nas camadas dos obstáculos e Ignore Self ligado. Se usar um sensor filho, escolha a raiz do veículo no seletor circular de **Self Root**. Sem referência, o sonar usa o Rigidbody pai, o CharacterController pai ou o próprio objeto, nessa ordem. Colliders filhos dessas raízes são ignorados. O sensor deve ser colocado na entidade cuja orientação deseja observar.
4. Entre em Play Mode, dê foco à aba Game e pressione **P**. O indicador central branco marca a entidade. O mapa começa vazio. Aguarde o progresso chegar a 100%. Se faltarem pontos, confirme a máscara, a presença de colliders sólidos e a distância. Em espaço aberto, repita o ping para aumentar a cobertura.
5. **M** alterna a vista superior e a vista 3D. **H** oculta ou mostra o HUD. Troque as teclas em Sonar Test Controls, ou selecione None para desativar um atalho. Instale os atalhos só no emissor a controlar. Habilite Auto Ping para repetir sem teclado.
6. Para testar na cena sem salvar configuração, adicione os componentes durante Play Mode. As edições feitas nesse modo são temporárias. Para mantê-las, configure a entidade em Edit Mode e salve as alterações desejadas manualmente.

## O que o mapa mostra

Por padrão a vista compacta olha diretamente de cima. X positivo fica à direita e Z positivo para cima. A altura não desloca os pontos nessa vista. Com Relative Orientation, a frente horizontal da entidade fica para cima e o mapa gira ao redor dela. A seta central acompanha o rumo. O círculo marca o alcance e cada divisão da grade mede um quarto do alcance. O alcance físico é esférico, então um eco muito acima ou abaixo também pode sair de alcance.

Por padrão a vista expandida usa perspectiva em terceira pessoa, centrada em Self Root ou no emissor. O mouse continua controlando a câmera do jogo. View Reference permite escolher o Transform seguido. Sem referência, usa a câmera filha do portador ou, se não houver câmera, os ângulos fixos View Angles. Orbit Pitch acrescenta 18° à inclinação, Orbit Distance define a distância em múltiplos do alcance (1,45) e Field Of View define o campo vertical (76°). A vista 3D mostra os ecos e o indicador central. A grade espacial é invisível. Show Grid afeta apenas as projeções horizontais. Essa vista reutiliza o mapa e não desenha a geometria da cena. As duas vistas mostram somente ecos armazenados dentro do alcance atual. Uma área vazia pode significar que nenhum raio chegou ali, inclusive por oclusão, e não garante passagem livre.

## Aquisição

**SonarData** configura o equipamento. **SonarComponent** congela os dados da emissão aceita em **CurrentPing** (SpatialEmission). O Id é local e temporário. Origin = posição de PingOrigin + rotação × LocalOriginOffset em metros, ignorando escala. Orientation, Direction, Right e PlaneNormal são mundiais. StartTime usa segundos de jogo. Alcance, resolução, máscaras, orçamento, forma e parâmetros visuais numéricos ficam fixos durante a coleta. A paleta é uma referência viva. Os colliders são consultados no instante de cada raio.

| Campo | Padrão | Efeito |
|---|---:|---|
| Range | 30 m | Distância máxima de cada consulta e raio exibido |
| Resolution | 512 | Direções principais por emissão, de 1 a 65536 |
| Rays Per Frame | 64 | Orçamento por frame, de 1 a 65536, capturado no início |
| Ping Interval | 1 s | Intervalo mínimo entre inícios automáticos. Pings manuais ignoram a espera |
| Auto Ping | desligado | Emite assim que estiver livre e no prazo. Não enfileira emissões atrasadas |
| Detection Mask | todas | Camadas físicas aceitas. Triggers são sempre descartados |
| Clear Memory On Ping | ligado | Limpa a grade no início de cada emissão aceita, manual ou automática. Desligue para acumular ecos entre pings |
| Rotate Samples Per Ping | ligado | Varia a orientação de forma determinística entre emissões |
| Ignore Self | ligado | Filtra a hierarquia do emissor, incluindo colliders filhos |


### Eco do terreno

No objeto **Portable Sonar**, abra **Sonar Component → Data → Eco do terreno**. Ligue **Terrain Echo** antes de emitir. O padrão é desligado. Funciona com TerrainCollider e com colliders classificados como Terrain, inclusive via Spatial Surface → Override Category.

- **Terrain Echo Radius** limita a distância entre cada ponto inicial e seus ecos extras, em metros. Comece com 3 m. Aumentar o raio cobre mais área com menor densidade.
- **Terrain Echo Budget** limita a quantidade adicional de amostras por ping. Comece com 2048 e experimente 4096 para mais detalhe. O máximo é 16384. Para registrar detalhes pequenos, diminua Cell Size e confira se Max Points comporta o resultado.
- **Adaptive Terrain Echo** vem ligado e só atua com Terrain Echo ativo. Estima uma área por direção e amplia o raio local quando a resolução cai ou o impacto está distante. O raio em metros é distância × √(2 × (1 − cos(semiabertura)) / Resolution), com mínimo de duas células e teto em Terrain Echo Radius. Na esfera completa, a 10 m, 64 raios dão 2,5 m por eco e 1024 raios dão 0,625 m, antes dos limites. O raio delimita uma busca, sem preencher automaticamente o disco.
- No modo adaptativo o sonar agrupa impactos de terreno por Cell Size. Desative Adaptive Terrain Echo para manter o raio fixo e agrupar os primeiros impactos em células de lado igual ao maior valor entre Cell Size e metade do raio. Guarda até 16384 centros. Distribui as tentativas em espiral no plano tangente local, limitando a quantidade pela área e pelo tamanho de célula. Os raios partem da origem capturada, respeitam Range, cone, máscaras e Stop On Hit. Alvos fora do cone consomem uma tentativa sem consulta física. Só entram no mapa novos impactos confirmados em Terrain dentro do raio. Não há preenchimento de áreas desconhecidas ou recursão.
- O HUD mostra **ECO** durante o detalhamento após as direções principais. As duas fases dividem Rays Per Frame. Sem impacto elegível o ping termina após a fase principal. Com Resolution 2652, Rays Per Frame 94 e 2048 extras, a coleta ocupa até 50 frames. A onda visual mantém a velocidade original. Os novos ecos aparecem quando a frente chega ou assim que são coletados se ela já passou. A coleta pode durar mais que a onda e adiar o próximo ping.
- **RaysProcessed** conta direções principais. **TerrainEchoProcessed** conta tentativas extras e **TerrainEchoHits** conta impactos extras antes da união por célula. **PingProgress** e **RaysRemaining** incluem as duas fases. Clear Memory On Ping, expiração e remoção dos pontos mais antigos por capacidade também valem para o eco.

### Emissão 3D

Resolution controla o número de direções. Reduzir esse valor aumenta o espaço entre os raios e pode perder alvos pequenos. Range controla a distância máxima. A coleta intercala setores de anéis diferentes desde o primeiro frame e distribui as tentativas de eco pela espiral. Rays Per Frame controla a velocidade da coleta. A ordem de processamento não muda o setor usado para bloqueio.

Directional Ping desligado usa a esfera. Ligado, concentra as amostras no cone de abertura total Emission Angle (0,1° a 360°). AngularSamples distribui as direções em anéis proporcionais ao ângulo sólido e reutiliza a distribuição. Dobrar a distância com a mesma resolução reduz a densidade sobre a esfera a aproximadamente um quarto.

Direction Reference define a orientação independentemente de Ping Origin. Direction Mode aceita Local Direction, Origin Forward, Local Euler Angles, World Direction e Target Transform. O vetor nulo usa a frente de referência. X positivo inclina para baixo e Y positivo gira para a direita. O eixo vertical é preservado.

### Detecção e bloqueio

No **Portable Sonar**, desmarque **Sonar Component → Data → Stop On Hit** e dispare outro ping. O HUD indica **1º eco** ou **Multi · N além** para a última emissão aceita. N conta direções com detecções além da primeira barreira antes do agrupamento em células. **Block Reveal On Hit** regula apenas o efeito no mundo. A parede opaca continua cobrindo o objeto na câmera normal. Procure o eco no mapa após a chegada da onda.

Em distribuições com vários anéis, uma amostra fica no eixo central para evitar a lacuna entre os raios do primeiro anel. Alvos pequenos fora do eixo ainda podem ficar entre amostras. Para mirar com a câmera, use o seletor de **Ping Origin** e escolha **Main Camera**, deixe **Direction Reference** vazio e use **Origin Forward**. O item da SampleScene sem essas referências parte da raiz do Player. O ping direcional concentra as amostras no cone.

Uma consulta reutiliza um buffer de 64 impactos na união de Detection Mask e Blocking Mask (ambas inicialmente todas). O sensor descarta triggers e, com Ignore Self, a hierarquia própria. Self Root vazio usa o Rigidbody pai, CharacterController pai ou o próprio objeto. O SpatialSurface ativo mais próximo consultado no collider ou pai restringe as permissões de camada. Os três campos começam ligados.

- **Sonar Component → Data → Emissão → Stop On Hit** vem ligado. Grava só o impacto detectável mais próximo até a primeira barreira inclusive. Desligue para registrar todos os impactos detectáveis na mesma direção até Range, inclusive atrás de barreiras. A escolha é capturada no início do ping. Exemplo em C# com `sonar.Data.StopOnHit = false;` antes de `sonar.Ping();`.
- Detectable e Detection Mask filtram os ecos nos dois modos. Cada direção continua consumindo uma única consulta. Vários ecos podem cair na mesma célula. O mapa pode registrar mais ecos do que direções. O shader mantém uma única frente por direção e seu bloqueio visual independente.
- Blocks Reveal define a primeira barreira pela distância entre os impactos bloqueadores, mesmo fora de Detection Mask. Desligar Block Reveal On Hit dispensa o corte visual por distância, mantendo a regra de detecção.
- Receives Reveal desliga ou permite a cor da superfície amostrada. Para excluir uma parte do casco, use colliders separados. É uma máscara por setor, sem identificação exata do material ou triângulo. Camadas fora das duas máscaras não fornecem dados para o shader.
- Se o buffer encher, a ordem dos resultados é incerta. O raio é contabilizado como saturado, sem eco e sem autorização visual.

**SonarClassifier** primeiro respeita Override Category do Spatial Surface ativo mais próximo. Depois procura uma correspondência de tag, depois de camada. Em cada etapa examina o collider e sobe pelos pais. O objeto mais próximo tem prioridade e a primeira regra no mesmo objeto vence. Tags vazias ou inexistentes são ignoradas. Uma regra com tag e máscara oferece duas formas alternativas de corresponder. A regra inicial associa Player a Entity. Sem regra explícita, a ordem é TerrainCollider ou MeshCollider com Terrain na hierarquia, CharacterController na hierarquia, Rigidbody ou ArticulationBody associado, objeto marcado Static e por fim Unknown. Isso identifica móveis parados, inclusive cinemáticos. Para plataformas movidas por Transform ou personagens sem controller, configure regras próprias. Nenhuma tag ou camada é criada. A categoria é gravada na captura. Para reclassificar tudo, limpe a memória e emita novamente.

## Memória

**SonarPoint** guarda Position e Normal mundiais, Category, DetectionTime em segundos de jogo, Intensity de 0 a 1 (1 nos impactos diretos) e SourceId do collider atingido. EntityId vale apenas na execução atual. Não há cores nem referências persistentes nos ecos.

**SonarGrid** usa um dicionário com chave floor(posição / CellSize) por eixo, inclusive em coordenadas negativas. Guarda a posição real do impacto, sem deslocar o mapa junto com o emissor.

| Campo | Padrão | Efeito |
|---|---:|---|
| Cell Size | 0,25 m | Aresta da célula. Mudar limpa as chaves antigas no próximo Update |
| Max Points | 10000 | Capacidade de 1 a 250000 células. Ao encher, remove a detecção mais antiga |
| Static Point Lifetime | 30 s | Terrain, StaticObject e Unknown |
| Dynamic Point Lifetime | 2 s | MovableObject e Entity |
| Refresh Existing Points | ligado | O impacto mais recente substitui todos os dados e renova a idade. Desligado mantém o primeiro até expirar |

Duas filas em ordem de detecção permitem expirar somente os pontos vencidos, inclusive entre pings. Empates na remoção por capacidade priorizam remover a fila estática, depois a ordem de inserção na fila. Os nós removidos são reutilizados, inclusive após limpar a memória. Com Clear Memory On Ping ligado, o mapa é preenchido progressivamente. Cancelar deixa os ecos parciais. Um pedido recusado não limpa a grade. Os tempos usam Time.time, que para com o jogo pausado. Móveis deixam rastros curtos, sem rastreamento de trajetórias.

## Visualização e custo

**SonarRenderData** configura **SonarRenderer**. A paleta RGBA usa azul para Terrain, cinza para StaticObject, verde para MovableObject, vermelho para Entity, amarelo para Unknown e branco para Player, o indicador central. Mudar a paleta afeta inclusive pontos antigos. Point Size controla o diâmetro em pixels da textura. Opacity controla a transparência dos ecos. Fade Over Time usa a vida da categoria, Fade By Spatial Distance usa a distância atual em 3D e Show Grid alterna a grade. O modo Points usa discos. Voxels usa cubos alinhados aos eixos do mundo com Voxel Size em metros. Hybrid soma ambos. Intensity controla o brilho. Player Size (8 pixels de textura) dimensiona a seta de orientação, limitada a um quarto da textura. A cor Player independe das categorias e da opacidade dos ecos.

A malha é refeita quando muda a memória ou o modo. Points usa 4 vértices por eco, Voxels 8 e Hybrid 12. A projeção, cores, intensidades e tamanhos são aplicados no shader DeepWatersSonar. O último desenho sobrepõe o marcador mesmo sem ecos nas duas vistas. A textura é reutilizada quando a imagem está estável. Não há GameObjects por ponto nem ordenação de transparência entre cubos. Use Points em mapas densos.

**SonarHUD** gera Canvas, RawImage e texto somente durante o uso. Size é o tamanho compacto em pixels de tela (256), Screen Position mede margens esquerda e superior (20, 20), Opacity controla todo o HUD e Expanded Size é a fração do menor lado da tela (0,8). O minimapa atualiza até 20 vezes por segundo. A vista expandida acompanha a câmera a cada LateUpdate. Ambas suspendem a renderização quando ocultas. Isso não altera a coleta.

Render Resolution regula a textura quadrada de 64 a 1024 pixels por lado (256 inicial). Dobrar o lado quadruplica os pixels. Não muda a quantidade de raios nem Cell Size. O texto mostra alcance, forma e abertura do último ping aceito, com estado e percentual da coleta. Antes do primeiro ping usa Data. A onda pode continuar após a coleta.


## Diagnóstico e limites

Consulte IsPinging, RaysProcessed, RaysRemaining, PingProgress, SaturatedRays, DetectedPoints e StoredPoints. CurrentPing.RadiusAt(Time.time) fornece o raio nominal mesmo sem onda visível. IsRevealing indica o efeito do mundo. Os Gizmos do emissor mostram origem, alcance, formato, pontos e limites. Show Classification Debug mostra a última regra aplicada.

O efeito URP usa uma passagem de profundidade por onda ativa, com limite de quatro ondas globais. Oclusão aproximada por setor e plano tangente local, com correção máxima de 5 m. Silhuetas estreitas, colliders móveis e materiais transparentes sem profundidade podem apresentar lacunas. A textura de bloqueio é reutilizada. A falta de suporte gráfico não impede o mapeamento. Os pontos continuam independentes. Não há reconstrução de terreno, contatos secundários ou iluminação após a passagem da frente.

Compact View e Expanded View escolhem Radar, Spatial ou Vertical Profile. O perfil lateral usa a frente do observador à direita. Show Relative Altitude e Show Distance anotam impactos por collider com limite de Max Markers. Distance Display Mode escolhe XZ ou 3D. Enable Altitude Filter usa a diferença de Y entre o ponto e o observador sem alterar a memória. Use hud.ViewMode para trocar a projeção atual.

### Cobertura da matriz 3D

No Portable Sonar, escolha Expanded View → Spatial e ligue Fit Spatial Map em Sonar Renderer. A câmera virtual recua o necessário para enquadrar o alcance e os pontos ainda na memória, mantendo a entidade no centro. O radar compacto mantém a escala de Range. Desligue o ajuste para usar o enquadramento manual anterior.

Para varrer o relevo em toda a área da esfera ou do cone, ligue Terrain Echo e Wide Terrain Echo em Sonar Component → Data e desligue Stop On Hit. Depois de atingir pelo menos um TerrainCollider, o orçamento de detalhamento percorre o disco XZ ou o setor projetado do cone com consultas verticais nos terrenos identificados. No modo direcional, a posição real do impacto também precisa estar dentro da abertura 3D capturada. Emissões inclinadas podem desperdiçar parte das tentativas fora da superfície útil. Só entram impactos dentro do alcance tridimensional e a chegada usa a distância ao emissor. Buracos, áreas fora dos terrenos atingidos e posições além do raio podem reduzir o total de pontos. Esta leitura por cima pode incluir terreno escondido atrás de obstáculos. Não mapeia cavernas por baixo. Stop On Hit ligado ou ausência de TerrainCollider mantêm a busca local por impactos. Com a busca ampla ativa, Terrain Echo Radius e Adaptive Terrain Echo só afetam a busca local.

Para acumular várias áreas ao explorar, desligue Clear Memory On Ping e ajuste Static Point Lifetime e Max Points. A matriz só mostra pontos armazenados. Filtros de altitude, fades e expiração continuam em vigor.


### Leitura de altitude e distância

Em **Sonar Renderer → Visual → Altitude e distância**, os dois mapas usam a posição atual do observador para modular a nuvem de pontos e os voxels, inclusive do terreno. As mudanças afetam a memória já exibida, sem precisar de outro ping.

- **Altitude Contrast** (0,6) clareia os ecos acima em direção ao canal mais brilhante da categoria e escurece os abaixo. Altitude Tolerance define a faixa neutra. **Altitude Span** (10 m) é o desnível adicional para contraste máximo. Branco já está no brilho máximo.
- **Distance Size Falloff** (0,45) reduz o tamanho dos pontos e voxels em até 45% na borda do mapa, pela distância 3D. Em Spatial a perspectiva também afeta o tamanho.
- Zero desativa cada ajuste. Show Relative Altitude e Show Distance continuam disponíveis para ler valores numéricos por objeto. Os marcadores não são criados individualmente para o terreno.
