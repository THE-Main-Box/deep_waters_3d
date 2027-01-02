# Referência de configuração

[Índice](README.md) · [Exercícios](Authoring.md). Os valores abaixo são pontos de partida. Presets podem sobrescrevê-los. Para editar o perfil completo abra **World → Advanced · full profile**. Campos de asset compartilhado afetam todos os consumidores. **Locate** mostra a origem e **Duplicate** local mantém dependências compartilhadas. **Reset** também limpa referências, preservando o ID do item.

## Mundo e biomas

| Local e propriedade | Uso e impacto |
|---|---|
| World profile, Seed, Dimensions, Chunk Size, Resolution, Elevation, Algorithm | Obrigatórios. Seed não vazia. Comece com 3 × 3 chunks, 256 m, 129 amostras, −220 a −10 m e Noise terrain. Dobrar a resolução aproximadamente quadruplica o trabalho por chunk. |
| World → Algorithm settings | Baseline 0,45 situa a altura no intervalo normalizado. Elevation cria relevo geral, Detail soma camadas locais. Amplitude 0–1, Wavelength ≥ 1 m. Use Key estável por camada. Para piso plano zere todas as amplitudes. |
| Terrain → Mode, Tiles, Edges | Procedural dispensa tiles. Para Hybrid ou Prebaked use TerrainData. Elevation, Depth, Relief e Edge Tolerance em metros filtram candidatos. Factor 0–1 e Width 16 m por lado controlam a geometria. [Compatibilidade de bordas](World.md#biomas-tiles-e-água). |
| Biomes → Id, Display Name, Map Color | ID único estável. Para renomear altere Display Name. A cor serve para diagnóstico. |
| Weight, Frequency, Elevation, Depth | Peso relativo inicial 1, frequência 0,25 ciclos por chunk. Faixas inclusivas em metros. Se ninguém for elegível vale o padrão global. Overrides usa células X/Z a partir de zero. |
| Terrain, Surfaces, Props, Liquids | Os três primeiros podem herdar o padrão global. Liquids vazio em um bioma representa área seca. Generate Liquids e Generate Props controlam a geração. |

## Água e pintura

- **Liquids** exige um Liquid por volume. Footprint (0,0,1,1) ocupa todo o chunk. Levels (−220,0) usa alturas relativas à origem. Sea Level afeta profundidade. Flow é velocidade em m/s. Free Surface, Render Surface e Dynamic Surface distinguem superfície livre, desenho e simulação. Resolution 3–254, comece em 64. Visual Override e Blend Width (8 m) são opcionais. Veja [física](LiquidPhysics.md) e [aparência](LiquidRendering.md).
- **Surfaces** exige definição com Layer e regra válida para pintar. Metres (4,4) é o período da textura em X/Z. Mesh Material atende geometria convencional. Map Color auxilia a leitura. Em Profile, Frequency 0,035 ciclos/m, Intensity 0,75 (0–1) e Softness 0,7 (0,05–1) modulam o ruído. Slope Fade 5° e Height Fade 3 m suavizam filtros. Cliff escolhe a superfície de paredão. Alphamap Size 16–1024 em potência de dois, inicialmente 64. Surface Blend Width 12 m e Surface Blend Intensity 1 atuam entre chunks independentemente de Transition.

## Recurso, definição e população

| Campo | Unidade, necessidade e diagnóstico |
|---|---|
| Assets → Definition → Source | Procedural requer Generator. Prefab usa Prefabs. SavedMeshes usa Meshes. Entre 1 e 64 variantes válidas. Variants determina a quantidade procedural. Seed local e ID participam da forma. |
| Geology generator | Shape Rock, Column ou Formation. Dimensions positivas em metros, Sides 4–24, Segments 2–12, Deformation 0–0,45 e Angularity 0–1. Rocks 2–12 só para Formation. Comece com 8 lados e 4 segmentos. |
| Scale, Materials, Surface, Collision | Scale positiva por eixo. Materials alterna por variante e prevalece sobre Surface. Default mantém colisões de prefab e cria caixa para mesh. None dispensa colisão, Box usa caixa. |
| Props → Prop profile | Library e Rules com candidatos válidos. Density 2 por 1.000 m² antes das perdas. Placement Passes 1–6. Max Instances 0 desliga o teto do perfil. Clustering 0–1, Cluster Size 35 m. Tamanhos menores geram manchas mais frequentes. |
| Rules → Asset, Tag, Weight | Escolha Asset ou deixe vazio e forneça Tag presente na biblioteca. Weight 1 inicial. Evite repetir uma regra por engano. |
| Surfaces, Minimum Weight, Water | Lista vazia aceita todos os solos. Caso contrário comece com peso mínimo 0,25 numa das superfícies. Any ignora água. Submerged e Dry consultam volumes gerados. |
| Slope, Depth, Elevation | Inclinação 0–90°, profundidade e elevação em metros. Confira a ordem mínimo–máximo. |
| Scale, Yaw, Spacing, Align, Offset | Multiplicador 0,8–1,2, giro 0–360°, separação horizontal 3 m. Align segue a normal. Offset vertical em metros corrige o pivô. |

**Atualização** — Alterou o gerador do asset, atualize a variante e regenere props. Mudou a pintura, regenere superfícies e depois props filtradas. Alterou bioma, seed do mundo, terreno ou volumes, regenere tudo. O relatório em Distribution descreve a última geração da prévia.

## Construção e controle

- **Construction → Model Set** define o catálogo. Parts requer ID, Footprint com (0,0,0) e Ports nas direções desejadas. Allow Vertical permite conexões verticais. Open By Default controla os vizinhos. Prefab substitui o exterior e Interior Prefab substitui o interior. Use a origem na âncora. Mass em kg e Volume em m³ são totais por módulo. Center Of Mass em metros desloca a carga. Para uma sala de 4 × 3 × 4 m o volume geométrico é 48 m³.
- **Model Set → Props** usa Prefab ou Primitive com Size em metros. Physical é opcional para carga móvel em um único lado. Grabbable habilita coleta física compatível. Comece com 10 kg e 0,012 m³ para testar. O tipo define o modelo. Posição, funções e conexões pertencem ao blueprint. [Montagem e restrições](Wiring.md).
- **Build → Devices** oferece equipamentos prontos. Active ligado e Broken desligado para teste. Thruster usa Max Force 120000 N, Direction local +Z, Min Power −1 e Max Power 1. As rampas usam unidades de potência por segundo. O corpo exterior recebe a força. [Grupos e comando](Navigation.md).
- **Camera** usa Field Of View 10–155°, Near e Far em metros, Mask por layer, Resolution 512 × 288 e Refresh Rate 1–60 Hz. Para mover, desbloqueie eixos e confira os limites em [Wiring](Wiring.md). **Sonar** usa Detection, Classifier e Display. Resolution 64–1024. [Detecção e custos](Sonar.md). Monitores precisam de Source compatível.
- **CommandConsole** é o ponto de operação da ponte (Bridge). Reach inicial 4 m. Panel Binding usa um caminho do Input System. Hide Instruments oculta instrumentos da sessão. [Interação física](Construction.md#interação-física) e [teclas da sessão](Sandbox.md). Para o jogador consulte [movimento](MovementLab.md), [salto](JumpComponent.md) e [equipamento](Items.md).
- **Ballast** usa Capacity em m³, Density em kg/m³, Fill Rate e Empty Rate em m³/s. Initial e Target são frações de 0 a 1. Com 1 m³, 1000 kg/m³ e 0,1 m³/s, o tanque vazio atinge 1000 kg de líquido em 10 s. Taxa zero interrompe a mudança naquele sentido. Center é o deslocamento local da carga, afetado pela escala da prop. A água armazenada altera a massa sem mudar o volume exterior.
- **PanelSettings** configura os controles físicos. Comece com Minimum 0, Maximum 1, Initial e Neutral 0. Spring retorna ao neutro. Step e Dead Zone em zero deixam o sinal contínuo sem faixa morta. Cooldown inicial de 0,15 s limita acionamentos. Axis local e Angles de −35° a 35° definem o arco visual. Separe Mode do botão da operação transmitida. Para um único Toggle use a saída Pressed.
