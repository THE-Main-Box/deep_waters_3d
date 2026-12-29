# Física de líquidos

## Água dinâmica em um comando

Fora do Play Mode, use **GameObject → Deep Waters → Água dinâmica**.

- Para completar a água do jogo, selecione **Ocean** ou **OceanRegion** antes de executar. O comando mantém os volumes, o asset e os componentes configurados. Adiciona Liquid Renderer e Liquid Surface nas faces livres que ainda não têm simulação.
- Sem um Liquid Component na seleção ou nos pais, o comando cria **Ocean** na origem com o asset Water, uma caixa de 26 × 6 × 26 m e nível em Y = 0. Mova o pai para posicionar a superfície. Ajuste **Box Collider → Size** da região para alterar as dimensões. Se mudar a profundidade, ajuste Center Y para menos metade da profundidade para manter o nível.
- Na mesma cena, a câmera ativa com tag MainCamera recebe Liquid Camera. Se o pai da câmera possui Player Movement, o comando também adiciona Liquid Interaction Component ao jogador quando ausente. Sem essa câmera, adicione os componentes manualmente. Outros objetos precisam de Rigidbody ou Movement Component e Liquid Interaction Component.
- **Ctrl+Z** desfaz a montagem. Salve a cena se quiser manter as adições. O comando não cria scripts de input nem altera os assets de prefab.

## Executar o teste

1. Em Project, abra **Assets → Scenes → LiquidPhysicsTest** com duplo clique. A cena é independente de SampleScene e não exige alterar a lista de cenas de build.
2. Entre em Play e dê foco à aba Game. A câmera do Player começa na plataforma seca. A superfície dinâmica da piscina oscila em torno de Y = 0. A piscina mede 26 × 6 × 26 m e o fundo está em Y = −6 m.
3. Observe o contato das caixas inclinadas. A esfera leve deve emergir, a esfera neutra deve permanecer submersa e a caixa mais densa deve chegar ao fundo. Observe a rotação na aba Scene.
4. Caminhe com WASD, olhe com o mouse e salte com Espaço. Avance pela borda da plataforma para entrar na água. Enquanto houver submersão com efeitos ativos, Espaço sobe e C desce. A direção horizontal segue o yaw. O salto é cancelado na transição. O controle usa o estado da última integração, com até um frame de atraso.
5. Com Gizmos ativos na aba Scene, habilite **Show Gizmos** no objeto. Cinza indica limites, vermelho e verde indicam os extremos inferior e superior, amarelo indica centro de massa, ciano indica centro de empuxo e sua força, magenta indica resistência. Os vetores mostram força dividida por 10 vezes a massa para facilitar a leitura. O texto exibe forças em N, massa, densidade, fração, volume submerso e contato. Na região, ciano delimita o volume e azul indica a superfície livre.
6. Em **External 900**, altere External Mass para 2688 kg e depois 3200 kg. Altere Center Of Mass em X para testar o torque. Volume zero elimina o empuxo. Em **Pool** altere Flow Velocity ou desligue Can Interact. O contato físico deve continuar quando apenas a permissão muda.
7. Para testar resistências, selecione **Assets → Blueprints → Liquids → Water**. Comece com ambos os coeficientes em zero, depois varie um de cada vez. O asset é compartilhado e edições de ScriptableObject em Play podem persistir. Valores iniciais de 1000 kg/m³, 1 s⁻¹ e 0 m⁻¹.

| Objeto | Volume (m³) | Massa ativa (kg) | Densidade (kg/m³) |
|---|---:|---:|---:|
| Sphere 500 | 1,7671 | 883,57 | 500 |
| Cube 750 | 3,375 | 2531,25 | 750 |
| Horizontal 1500 | 2,4 | 3600 | 1500 |
| Vertical 800 | 3 | 2400 | 800 |
| Neutral 1000 | 1,7671 | 1767,15 | 1000 |
| External 900 | 2,688 | 2419,2 | 900 |
| Player | 0,08 | 80 | 1000 |

As esferas usam 4πr³/3 com raio de 0,75 m. Caixas usam o produto das dimensões. A massa própria reservada da caixa externa é 500 kg. O Player tem volume de deslocamento configurado independentemente do tamanho da cápsula de colisão.

## Configurar novos volumes e objetos

1. Em Project use **Create → Scriptable Objects → Liquid**. Preencha id, nome, densidade e taxas de resistência. O campo antigo resistance migra para linearResistance. Surface Tension e Wave Damping alimentam as regiões com Liquid Surface.
2. Crie um GameObject e use **Add Component → Liquid Component**. Use o círculo ao lado de Liquid para selecionar o asset. Crie um filho e adicione **Liquid Region**. O BoxCollider é obrigatório e configurado como trigger. Edite Center e Size. Para a superfície horizontal mantenha a caixa alinhada a Y. Crie outros filhos para trechos adjacentes ou sobrepostos.
3. Para um objeto físico use collider sólido, Rigidbody dinâmico com gravidade e **Liquid Interaction Component** na raiz. Não é necessário Rigidbody no sensor. Para o Player use CharacterController, MovementComponent, JumpComponent, PlayerInputReader, PlayerMovement e LiquidInteractionComponent na mesma raiz. A cena de teste adiciona esses comportamentos à instância do prefab. O prefab original fica intacto.
4. Configure massa em kg, Volume em m³, Center Of Mass em metros locais sem escala. Se Self Mass estiver desmarcado, External Mass é a massa total. Uma única fonte ativa alimenta o Rigidbody e os cálculos. Use um integrador por objeto. Se ambos existirem o Rigidbody tem prioridade.

```csharp
interaction.SetMass(500f);
interaction.SetExternalMass(950f);
interaction.SetSelfMass(false);
interaction.SetVolume(1f);
interaction.SetCenterOfMass(new Vector3(0f, -0.2f, 0f));
interaction.InvalidateGeometry(); // após adicionar ou remover colliders em runtime
```

## Responsabilidades e ciclo de vida

- **Liquid** armazena apenas propriedades compartilhadas. **LiquidComponent** administra regiões do dono mais próximo na hierarquia. RegisterRegion e RemoveRegion vinculam e desvinculam. RefreshRegions reconcilia a hierarquia após mudanças estruturais, inclusive se um grupo intermediário for movido.
- **LiquidRegion** mantém uma lista de sensores ativos. FlowVelocity é mundial em m/s. HasSurface declara uma superfície livre. SurfaceHeight retorna NaN sem superfície. Nesse caso a caixa delimita apenas a ocupação finita. Seu topo não define um nível de oceano.
- **ILiquidInteractable** expõe estado, massa, velocidade, aplicação de forças e eventos. **LiquidInteractionComponent** implementa o contrato e concentra o cálculo. A cada passo cruza os limites dos colliders com os sensores ativos na mesma cena e confirma cada par por Physics.ComputePenetration ou por amostras na faixa dinâmica. Assim detecta objetos inicialmente imersos, sem depender de OnTriggerEnter ou de um corpo cinemático extra. ContactCount conta pares físicos por região. O dicionário é reutilizado e reconciliado integralmente a cada passo. Desativar ou destruir sensores invalida os contatos no passo seguinte.
- **InLiquid** expressa contato com pelo menos uma região válida. EnteredLiquid e ExitedLiquid são bordas globais. UpdatedInLiquid ocorre a cada passo em contato. CanInteract do corpo, da instância e do sensor controlam as forças. EffectsActive exige também fração submersa positiva. Desligar o componente de interação encerra o contato. Objetos sem integrador suportado não recebem simulação.
- **LiquidGeometry** lê extremos mundiais, orientação e dimensões. A geometria física é atualizada a cada passo. geometryDirty invalida a lista de colliders. physicsMassDataDirty aplica massa e centro e atualiza inércia automática. densityDirty recalcula massa/volume. Volume zero usa float.MaxValue como sentinela de densidade e dá empuxo zero. As entradas inválidas são saneadas antes do cálculo. O mínimo de massa é 0,001 kg.
- Não há cópias dos modificadores de movimento nem flags de restauração. Permissão, seleção, geometria mundial e forças dinâmicas são verificadas por passo. Não há cache de seleção que mantenha um sensor antigo após a saída.

## Geometria e combinação

Uma esfera única contida lateralmente em uma caixa de água sem rotação usa a integral da área da seção circular e seu primeiro momento. Na superfície dinâmica a esfera usa a altura no XZ do centro, aproximando localmente a água por um plano. O atalho de imersão total exige que o corpo esteja abaixo da maior depressão possível. Nos outros casos são usadas 512 posições locais estratificadas e reutilizadas por forma. O teste transforma cada amostra por escala, rotação e posição e rejeita pontos externos a cápsulas e esferas. Os pontos de cada caixa envolvente orientada são ponderados pelo volume da caixa. Amostras internas a um collider anterior são descartadas para aproximar a união. Triggers e colliders de outro Rigidbody não contribuem. O Player usa sua cápsula.

A fração molhada normalizada multiplica o volume configurado. Cada amostra ocupada usa a maior densidade e, separadamente, a maior taxa de resistência relativa naquele ponto. Empates usam a primeira região na ordem de ativação. A mesma amostra contribui uma vez mesmo com sensores duplicados. CurrentRegion e CurrentLiquid indicam a região mais densa encontrada. HighestDragLiquid indica a maior taxa local. A força usa a média ponderada de todas as parcelas, inclusive em regiões adjacentes. O centro de empuxo é o centroide ponderado pela massa de fluido deslocada. Em líquido homogêneo coincide com o centroide do volume molhado.

## Forças e integração

O empuxo em N é a soma de densidade × volume deslocado × módulo da gravidade, mais Float Effect Value Modifier uma única vez. O resultado mínimo é zero e a direção é oposta a Physics.gravity. Sem volume deslocado ou sem gravidade não se aplica empuxo. A gravidade normal continua ativa. Equilíbrio de forças não garante equilíbrio de torque.

A taxa local é linearResistance + quadraticResistance × módulo de (velocidade − corrente). A média volumétrica inclui a parcela seca com taxa zero. A corrente equivalente é ponderada pelas taxas. A força é massa × (corrente − velocidade) × k / (1 + k × dt). Isoladamente reduz a velocidade relativa pelo fator 1 / (1 + k × dt), sem inversão. Outras forças, colisões e comandos continuam independentes.

O Rigidbody recebe AddForceAtPosition em FixedUpdate no centro de empuxo e resistência no centro de massa. O amortecimento angular adicional é um torque de aceleração proporcional à fração, com integração implícita, sem alterar angularDamping ou constraints. O CharacterController recebe força/massa por AddAcceleration em BeforeIntegration. Esse acumulador já é consumido pelo MovementComponent. Não existe segundo Move ou alteração permanente de Drag, gravidade ou multiplicadores.

## Limitações

- O custo de contato cresce com o número de regiões ativas e colliders. A amostragem cresce com formas e regiões em contato. Não há varredura global da cena, LINQ ou criação de listas no passo normal.
- Heranças de escala com cisalhamento, superfícies inclinadas e malhas arbitrárias não têm recorte exato. Formas fora dos tipos básicos usam caixa global para estimativa. Pequenas imersões, sobreposições e formas finas podem apresentar erro ou oscilações discretas. Alterar escala muda a fração geométrica e não o volume fornecido manualmente.
- A aproximação usa velocidade linear no centro de massa. Não modela forças hidrodinâmicas por face. O controle aquático é experimental e a resistência pode reduzir a velocidade atingível.
- A pasta Surface contém a simulação de alturas. Os efeitos de Rendering estão descritos em [Renderização de líquidos](LiquidRendering.md).

Os testes de Edit Mode estão em Assets/Editor/LiquidPhysicsTests.cs. Use Window → General → Test Runner, Edit Mode e filtre LiquidPhysicsTests.

## Superfície dinâmica

Em **LiquidPhysicsTest**, selecione **Water · Y = 0 → Pool**. Ao iniciar Play, observe a esfera e as caixas entrando na piscina. Atravesse a superfície com o Player e acompanhe a propagação. Para adicionar a simulação a outra caixa, selecione o objeto com **Liquid Region**, marque **Has Surface** e use **Add Component → Liquid Surface**. O componente funciona sem câmera ou renderer. Para a parte visual siga [LiquidRendering](LiquidRendering.md).

**LiquidRegion.SurfaceHeight** conserva o nível de repouso. **SurfaceHeightAt(posição)** soma o deslocamento bilinear no XZ mundial. As caixas podem girar sobre Y. Sem superfície livre a consulta retorna NaN. O trigger continua plano. A busca de contatos estende os limites até as cristas e, junto à superfície, testa o ponto inferior e amostras volumétricas contra o nível local. Assim um corpo acima do trigger pode receber empuxo e outro num vale pode sair do líquido.

| Configuração | Efeito |
|---|---|
| Enable Dynamic Surface | Ativa o grid. Desativar volta ao nível de repouso e libera as ondas procedurais visuais. |
| Resolution X e Z | 3 a 255 pontos independentes em cada eixo local. Espaçamento em metros igual à dimensão dividida pelo número de intervalos. |
| Surface Tension e Wave Damping no asset Liquid | Rigidez de retorno em 1/s² e amortecimento em 1/s. Stiffness e Damping leem esses valores compartilhados. |
| Propagation | Coeficiente do laplaciano em m²/s². 9 corresponde a velocidade característica de 3 m/s. Zero desacopla os vizinhos. |
| Max Displacement | Limite bilateral em metros, até a profundidade da caixa. Zero desativa a simulação. |
| Simulation Rate | 1 a 120 passos por segundo acumulados em FixedUpdate. |
| Interaction Strength | Ganho em 1/s das perturbações dos corpos. Zero permite receber ondas sem produzi-las. |
| Wake Distance | Alcance vertical da esteira em metros, a partir dos extremos de cada collider. Padrão de 0,6 m acima e abaixo da água. Zero exige cruzar o nível. |
| Interaction Radius | Raio em metros. O mínimo é 1,5 vez o maior espaçamento para a esteira e 0,75 vez para um impulso vertical isolado. Use pelo menos dois espaçamentos para uma resposta mais suave. |
| Boundary Mode | Fixed mantém o perímetro em repouso. Reflecting usa gradiente normal nulo. Alterar o modo ou a resolução reinicia o grid. |
| Sleep Threshold | Limiar numérico para deslocamento em metros e velocidade em m/s. O grid adormece quando ambos ficam abaixo do limiar. Zero conserva perturbações pequenas. |

O solver mantém dois arrays por região. Primeiro atualiza todas as velocidades usando as alturas anteriores e o laplaciano de quatro vizinhos ponderado pelo espaçamento de cada eixo. Depois avança as alturas. O amortecimento é implícito. Ao atingir o limite de altura, a velocidade local é zerada. O passo é subdividido conforme a frequência máxima estimada, até 16 subpassos. Acima disso a rigidez e a propagação efetivas diminuem juntas para preservar estabilidade. Há um teto de oito passos acumulados por FixedUpdate. O custo de cada subpasso é proporcional ao número de pontos. Durante o repouso só se verifica a configuração.

A esteira usa a altura no XZ do centro de cada collider. Uma única região recebe a contribuição mais forte por corpo. Entrada desloca água para cima, saída para baixo. A contribuição vertical usa a velocidade relativa multiplicada por min(1, módulo da velocidade vertical dividido por 3 m/s) para reduzir realimentação em pequenas oscilações. A velocidade horizontal gera impulsos opostos à frente e atrás, com intensidade suavemente reduzida até Wake Distance. Um corpo seco usa a própria velocidade, sem influência da corrente. Aproximar-se sem entrar na água não registra contato, não inicia natação e não produz força sobre o corpo. A perturbação vertical exige imersão e cruzamento do nível local. Os impulsos entram no próximo avanço, sem alterar diretamente o empuxo. A resposta é aproximada, sem conservação exata de energia ou volume. Cada região evolui separadamente, sem transferência de ondas através da fronteira. Objetos estreitos e entradas muito rápidas podem escapar da amostragem.

### Lotes locais de interação

Cada corpo em movimento que afeta a água executa um lote por chamada do seu integrador, inclusive quando possui vários colliders. Três corpos ativos geram três lotes, quatro geram quatro. A posição de maior influência define o centro. Cada ponto dentro do raio recebe de uma vez o impulso central e a contribuição da velocidade horizontal projetada no plano local. A contribuição horizontal tem sinais opostos nos dois lados e ambos os termos se anulam suavemente na borda. Isso evita três varreduras separadas e não exige listas de comandos. Corpos parados em relação ao meio ou longe da superfície não emitem lotes.

A propagação continua compartilhada por toda a região a cada passo do solver. Um ponto comum a dois lotes recebe ambas as contribuições antes do avanço. O número de lotes de interação não multiplica os passes de desenho ou as atualizações de textura.

Para uma perturbação manual em Play, depois da inicialização da região, use coordenadas mundiais e velocidade vertical em m/s. O impulso independe de Interaction Strength.

```csharp
var region = GetComponent<LiquidRegion>();
var surface = region.DynamicSurface;
if (surface)
{
    var point = region.Bounds.center;
    surface.AddImpulse(point, 1.5f);
    float level = region.SurfaceHeightAt(point);
}
```
