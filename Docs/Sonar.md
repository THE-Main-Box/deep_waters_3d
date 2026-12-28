# Sonar de Deep Waters

## Sonar equipado no Player

Para usar o botão direito no ping e o esquerdo na troca de vista, siga [Itens equipados e interação](Items.md). Na SampleScene, o slot 1 equipa o filho Portable Sonar. SonarItem controla os componentes desse objeto por OnEquip e OnUnequip, incluindo a suspensão de Auto Ping quando guardado. SonarTestControls fica desativado durante a execução. Os atalhos abaixo servem para testes sem o adaptador.

## Teste independente, sem arrastar referências

1. Na Hierarchy, selecione a raiz da entidade observada. Use um objeto que tenha chão e paredes com colliders a menos de 30 m. Não precisa de Rigidbody, câmera própria ou scripts do Player.
2. No Inspector, use **Add Component** e procure, nesta ordem, **Sonar Component**, **Sonar Renderer**, **Sonar HUD** e **Sonar Test Controls**. Todos ficam no mesmo GameObject. Para medir um NPC sem mostrar um mapa, basta o primeiro.
3. Mantenha Detection Mask nas camadas dos obstáculos e Ignore Self ligado. Se usar um sensor filho, escolha a raiz do veículo no seletor circular de **Self Root**. Sem referência, o sonar usa o Rigidbody pai, o CharacterController pai ou o próprio objeto, nessa ordem. Colliders filhos dessas raízes são ignorados. O sensor deve ser colocado na entidade cuja orientação deseja observar.
4. Entre em Play Mode, dê foco à aba Game e pressione **P**. O indicador central branco marca a entidade. O mapa começa vazio. Aguarde o progresso chegar a 100%. Se faltarem pontos, confirme a máscara, a presença de colliders sólidos e a distância. Em espaço aberto, repita o ping para aumentar a cobertura.
5. **M** alterna a vista superior e a vista 3D. **H** oculta ou mostra o HUD. Troque as teclas em Sonar Test Controls, ou selecione None para desativar um atalho. Instale os atalhos só no emissor a controlar. Habilite Auto Ping para repetir sem teclado.
6. Para testar na cena sem salvar configuração, adicione os componentes durante Play Mode. As edições feitas nesse modo são temporárias. Para mantê-las, configure a entidade em Edit Mode e salve as alterações desejadas manualmente.

## O que o mapa mostra

A vista compacta olha diretamente de cima. X positivo fica à direita e Z positivo para cima. A altura não desloca os pontos nessa vista. Com Relative Orientation, a frente horizontal da entidade fica para cima e o mapa gira ao redor dela. A seta central acompanha o rumo. O círculo marca o alcance e cada divisão da grade mede um quarto do alcance. O alcance físico é esférico, então um eco muito acima ou abaixo também pode sair de alcance.

A vista expandida usa perspectiva em terceira pessoa, centrada no emissor. O mouse continua controlando a câmera do jogo. View Reference permite escolher o Transform seguido. Sem referência, usa a câmera filha do portador ou, se não houver câmera, os ângulos fixos View Angles. Orbit Pitch acrescenta 18° à inclinação, Orbit Distance define a distância em múltiplos do alcance (1,45) e Field Of View define o campo vertical (76°). A vista 3D mostra somente os ecos. A grade espacial é invisível. Show Grid afeta apenas o minimapa. Essa vista reutiliza o mapa e não consulta a câmera da cena. As duas vistas mostram somente ecos armazenados dentro do alcance atual. Uma área vazia pode significar que nenhum raio chegou ali, inclusive por oclusão, e não garante passagem livre.

## Aquisição

**SonarData** contém a configuração serializável. **SonarComponent** emite e mantém a memória. A origem mundial, rotação, máscara, raiz ignorada, alcance e conjunto de direções ficam fixos durante a emissão. Os objetos do ambiente continuam sujeitos à simulação do jogo. O instante de cada impacto é o do frame em que foi medido.

| Campo | Padrão | Efeito |
|---|---:|---|
| Range | 30 m | Distância máxima de cada consulta e raio exibido |
| Resolution | 512 | Total de direções por emissão, de 1 a 65536 |
| Rays Per Frame | 64 | Orçamento por frame, de 1 a 65536, ajustável durante a emissão |
| Ping Interval | 1 s | Intervalo mínimo entre inícios automáticos. Pings manuais ignoram a espera |
| Auto Ping | desligado | Emite assim que estiver livre e no prazo. Não enfileira emissões atrasadas |
| Detection Mask | todas | Camadas físicas aceitas. Triggers são sempre descartados |
| Clear Memory On Ping | ligado | Limpa a grade no início de cada emissão aceita, manual ou automática. Desligue para acumular ecos entre pings |
| Rotate Samples Per Ping | ligado | Varia a orientação de forma determinística entre emissões |
| Ignore Self | ligado | Filtra a hierarquia do emissor, incluindo colliders filhos |

A esfera de Fibonacci distribui as alturas em faixas iguais e avança aproximadamente 137,51° por direção. O vetor de direções é reutilizado enquanto Resolution não mudar. Com os padrões, uma emissão ocupa oito Updates. Sem ping ativo não há consultas. Cada direção faz uma única consulta sem alocação e registra apenas o impacto válido mais próximo. O buffer permite filtrar colliders próprios sem emitir raios extras. Quando a consulta preenche as 64 entradas, o Unity não garante que o resultado inclua a superfície mais próxima. A direção é descartada e SaturatedRays aumenta. Reduza sobreposições ou restrinja a máscara nesses casos.

**SonarClassifier** primeiro procura uma correspondência de tag, depois de camada. Em cada etapa examina o collider e sobe pelos pais. O objeto mais próximo tem prioridade e a primeira regra no mesmo objeto vence. Tags vazias ou inexistentes são ignoradas. Uma regra com tag e máscara oferece duas formas alternativas de corresponder. A regra inicial associa Player a Entity. Sem regra explícita, a ordem é CharacterController na hierarquia, TerrainCollider, Rigidbody ou ArticulationBody associado, objeto marcado Static e por fim Unknown. Isso identifica móveis parados, inclusive cinemáticos. Para plataformas movidas por Transform ou personagens sem controller, configure regras próprias. Nenhuma tag ou camada é criada. A categoria é gravada na captura. Para reclassificar tudo, limpe a memória e emita novamente.

## Memória

**SonarPoint** guarda Position e Normal mundiais, Category, DetectionTime em segundos de jogo, Intensity de 0 a 1 (esta versão atenua de 1 até 0,5 no alcance máximo) e SourceId do collider atingido. EntityId vale apenas na execução atual. Não há cores nem referências persistentes nos ecos.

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

**SonarRenderData** configura **SonarRenderer**. A paleta RGBA usa azul para Terrain, cinza para StaticObject, verde para MovableObject, vermelho para Entity, amarelo para Unknown e branco para Player, o indicador central. Mudar a paleta afeta inclusive pontos antigos. Point Size controla o diâmetro em pixels da textura. Opacity controla a transparência dos ecos. Fade Over Time usa a vida da categoria, Fade By Distance usa a distância atual em 3D e Show Grid alterna a grade. O modo Points usa discos. Voxels e Hybrid são reservados e também exibem Points. Voxel Size ainda não tem efeito.

A textura pronta é reutilizada quando não há mudanças na vista, nas cores ou nos ecos nem esmaecimento em curso. A malha reúne os pontos em quads globais. Só é refeita ao mudar a versão da memória. O shader DeepWatersSonar calcula projeção, tamanho, cor e atenuação. Um comando desenha os ecos e, somente no minimapa, outro desenha os indicadores e a grade em RenderTexture privada. Não há geometria do sonar nas câmeras do mundo, oclusão por profundidade entre ecos ou GameObjects por ponto.

**SonarHUD** gera Canvas, RawImage e texto somente durante o uso. Size é o tamanho compacto em pixels de tela (256), Screen Position mede margens esquerda e superior (20, 20), Opacity controla todo o HUD e Expanded Size é a fração do menor lado da tela (0,8). O minimapa atualiza até 20 vezes por segundo. A vista expandida acompanha a câmera a cada LateUpdate. Ambas suspendem a renderização quando ocultas. Isso não altera a coleta.

Três ajustes independentes determinam o detalhe. Resolution aumenta os raios por ping. Cell Size menor separa impactos próximos e pode ocupar mais memória. Render Resolution muda apenas a textura quadrada, de 64 a 1024 pixels por lado, inicialmente 256. Alterar Render Resolution não muda a quantidade de raios nem a grade.

## API e diagnóstico

```csharp
// sensor é um SonarComponent na entidade. hud é opcional.
if (sensor.Ping())
    Debug.Log("Emissão iniciada");
hud.ToggleExpanded();
hud.ToggleVisibility();
```

Ping retorna false se o emissor estiver ocupado ou desativado. CancelPing interrompe a emissão sem apagar os ecos ou o progresso parcial. ClearMemory limpa somente a grade. Para manter o mapa vazio, desligue Data.AutoPing e cancele antes de limpar. Consulte IsPinging, PingProgress, RaysProcessed, StoredPoints, SaturatedRays, PingOrigin e Grid.Points. SonarRenderer.Render devolve uma textura de propriedade do renderer. SonarTestControls usa o teclado do Input System sem editar Input Actions.

Em Scene, selecione o emissor com Gizmos ligados. Show Range desenha o alcance atual, Show Origin marca a última origem e Show Points mostra os ecos em memória. Desligue Show Points para evitar custo de debug em mapas densos. A versão inicial não simula tempo de propagação, reflexão, refração, salvamento ou navegação de câmera independente.
