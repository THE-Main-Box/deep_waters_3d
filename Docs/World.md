# Fundo oceânico procedural

## Início rápido

Em **Tools → Deep Waters → World Editor**, abra **Open Sandbox** primeiro para usar o Nereida. Escolha **Flat Sandbox** (plano, sem obstáculos), **Rocky Sandbox** (afloramentos), **Deep Sandbox** (relevo acentuado e névoa) ou **Custom World** (base editável com água). Clique em **Create preset**, salve e use **Validate → Generate**. Para navegar, clique em **Assign profile → Play sandbox**. Ajuste o spawn caso a seed deixe um obstáculo próximo. Consulte [Sandbox](Sandbox.md).

O preset copia configurações do Lagoon para subassets do novo perfil. **Duplicate** na barra superior copia as configurações do mundo atual. Texturas, prefabs, meshes, TerrainData e materiais de referência podem ser compartilhados. O **Duplicate** dentro de uma seção copia somente o item selecionado. **Reset** restaura os campos desse item após confirmação. Use **Locate** para encontrá-lo.

Em **Biomes**, crie um bioma ou use **Associate existing biome**. Biomas novos recebem uma cópia das regiões de água iniciais se a camada estiver ligada. Um bioma já existente com lista vazia permanece seco. **Advanced · full profile** mantém todas as configurações. Mudanças de seed, bioma, relevo e líquido exigem regeneração geral.


Em **Tools → Deep Waters → World Editor**, use **New profile** para criar um WorldProfile com ruído editável incorporado. O Inspector edita o asset diretamente. Para compartilhar um algoritmo entre perfis, crie um asset em **Create → Deep Waters → World → Noise terrain** e atribua-o em Algorithm. Alterar esse asset afeta todos os perfis que o referenciam.

1. Informe uma seed textual ou numérica. **Randomize seed** gera e grava uma nova string no perfil.
2. Dimensions conta chunks em X e Z. Chunk Size é o lado em metros. Resolution é a quantidade de amostras por lado, de 33 a 4097 na forma 2ⁿ + 1. Elevation define as cotas mínima e máxima relativas ao Y da origem. Com água em Y = 0, os padrões vão de −220 a −10 m.
3. Em **Algorithm settings**, ajuste Baseline, Elevation e Detail. Wavelength é o espaçamento em metros da grade de ruído. Amplitude é uma fração do intervalo vertical. Use chaves distintas para campos independentes. O resultado é limitado a [0, 1].
4. Use **Validate** e **Generate**. A grade ciano representa a configuração atual. Após alterações use **Regenerate** para substituir o preview. **Clear**, fechar a janela, trocar de cena ou entrar em Play remove os terrenos temporários. O perfil permanece.

## Runtime e extensão

Adicione **WorldManager** a um objeto da cena e atribua o perfil. A posição é o canto mínimo X/Z e o datum vertical. Rotação e escala são ignoradas. Para um fluxo externo, desligue Generate On Enable e chame `manager.Generate(profile)` com o componente ativo. `Clear()` libera terrenos, colliders e TerrainData. O mundo inteiro carrega de forma síncrona. A validação limita cada carregamento a 1024 tiles e 34 milhões de amostras. Comece com poucos tiles para evitar pausas.

Em `Assets/Scripts/Enviroment/World/`, WorldGenerator produz alturas [z,x] sem criar objetos. WorldLoader cria Terrain, TerrainCollider e vínculos entre vizinhos. Para consultar um único tile use `new WorldGenerator(profile).GenerateChunk(new Vector2Int(0,0))`. Os índices partem de zero e excluem o limite superior.

Para outro algoritmo, derive de TerrainGenerationAlgorithm, adicione CreateAssetMenu e implemente `float Height(uint seed, double x, double z)`. As coordenadas são metros desde a origem comum da grade. Retorne altura normalizada e use Problem para validar parâmetros. Use SeedProvider.Derive para sistemas e camadas independentes. Para manter continuidade, use coordenadas globais dos pontos de ruído em vez de uma nova seed por tile. A reprodução pressupõe os mesmos parâmetros e a mesma versão do algoritmo. Não há persistência de saves ou streaming nesta etapa.

## Biomas, tiles e água

No World Editor, selecione o perfil. **Biomes → Create and add to world** cria um BiomeProfile e o inclui na lista. Para reutilizar, atribua o asset em Biomes e abra-o em Edit asset. Dê um ID único e estável a cada bioma, inclusive ao duplicar. Ajuste cor, peso e frequência espacial. Os filtros usam a elevação central do algoritmo global em metros e a profundidade abaixo de Sea Level. Sem candidato, o chunk usa os padrões do mundo. Overrides fixa um bioma cadastrado por célula. **Terrain → Create asset** cria outro ruído para atribuir em Terrain do bioma. Para trocar a distribuição, derive de BiomeDistribution, implemente Select e atribua em Distribution. Devolva um perfil da lista ou null.

**Terrain** usa Procedural por padrão. Em Tiles do bioma ou do mundo adicione um TerrainData. Uma lista local preenchida tem precedência. Configure faixas de elevação, profundidade e relevo de referência em metros. Edge Tolerance limita o desvio em cinco amostras por borda. O gerador reamostra as alturas normalizadas nas dimensões do mundo e preserva o asset original. Hybrid usa o algoritmo quando falta um tile compatível. Prebaked exige cobertura completa. Ambos usam o algoritmo global como referência para seleção.

Em **Transition**, Factor 1 une bordas e 0 mantém o desnível. Width é a largura em metros de cada lado, limitada a meio chunk. Entre biomas vale o menor fator e a maior largura. **Edges** substitui o par uma vez a partir da célula de menor coordenada, para +X ou +Z com North. Desníveis recebem malha e MeshCollider. Cliff Material é opcional.

Em **Liquids → Create asset**, configure o Liquid existente ou reutilize Water. Ative **Generate Liquids** e adicione volumes em Liquids do bioma ou no padrão do mundo para chunks sem bioma. Lista vazia indica área seca. Em Overrides use Replace Liquids para definir outra lista por chunk. Footprint é um retângulo XZ em frações de 0 a 1. Levels indica fundo e topo em metros relativos à origem. Sea Level é referência de profundidade e não preenche água automaticamente. Evite sobrepor volumes ou manter um oceano manual sobre o gerado.

Use o mesmo Liquid para a física e Visual Override para cores locais. Blend Width em metros mistura neblina e tonalidade perto da divisa. O shader e as propriedades físicas continuam sob controle do sistema de líquidos. Regiões retangulares idênticas são agrupadas quando possível. Grids dinâmicos separados não propagam ondas entre si. LiquidCamera mantém o limite de 16 regiões visíveis.

**Validate** verifica as configurações, a disponibilidade de tiles e os volumes. Após **Generate**, os filtros da Scene destacam biomas, transições de vermelho a verde e água em azul. Use **Regenerate** após editar.

## Surfaces

1. Abra **World Editor → Surfaces** com um mundo selecionado. Em **Library** crie ou escolha uma biblioteca. **Surface → Create Surface** adiciona uma definição a essa biblioteca com TerrainLayer e material URP Lit próprios. Defina nome, tags, ID único e Metres (repetição em XZ).
2. Em **Procedural texture → Recipe**, escolha Sand, Rock ou Sediment. Ajuste cores, seed, frequência, contraste, intensidade e resolução (potência de dois, 32–2048). **Generate / refresh preview** gera a prévia. **Save texture asset** salva um Texture2D reutilizável. Também é possível escolher uma textura importada em Saved or imported, preferencialmente com Wrap Mode Repeat. **Apply to selected layer and material** modifica explicitamente os assets selecionados, inclusive se compartilhados. A geração do mundo apenas lê os originais.
3. Em **Profile** crie um perfil e use **Add rule from library** para cada superfície. Ajuste pesos, ângulo em graus, elevação e profundidade em metros, e faixas de suavização. A primeira regra com peso positivo cobre amostras sem correspondência. Em Cliff escolha uma definição com material para os paredões. O lado de menor coordenada tem prioridade.
4. Selecione **Use profile as world default** ou escolha o bioma e **Assign profile to biome**. Biomas sem perfil herdam o padrão. Use **Generate** uma vez e **Regenerate surfaces** para repintar os dados existentes. Alterações de seed global, distribuição de biomas ou geometria exigem **Regenerate**. O filtro Surfaces mostra uma amostra predominante por chunk.
5. No mundo, Alphamap Size controla a resolução. Surface Blend Width é a largura em metros de cada lado, limitada a meio chunk. Intensity 1 iguala pesos nas bordas compartilhadas, inclusive nos cantos. Use um perfil padrão para evitar vizinhos sem pintura. A escala e a fase da textura usam a grade global. A pintura síncrona limita o conjunto a 67.108.864 pesos.

Para personalizar a distribuição, derive de `SurfaceDistribution`, implemente `Score` e atribua o asset a Algorithm no perfil. Retorne uma pontuação não negativa usando a seed por superfície e a amostra global. O pintor aplica máscaras, suavidade, mistura e normalização. Em gameplay, `WorldManager.SampleSurface(posição, lista)` devolve a superfície dominante no XZ e preenche uma lista de SurfaceWeight. A consulta lê o alphamap e aloca uma pequena matriz. Evite usá-la em massa a cada frame.

## Assets e Props ambientais

**Caminho curto** — Em **Assets**, escolha Rock, Formation ou Column → **New procedural asset**. O gerador fica dentro da definição. Ajuste dimensões, materiais ou Surface, colisão, seed e Variants. Use **Generate / refresh variant** para visualizar e **Reroll only this variant** para modificar só o índice escolhido. **Register in library + add to prop profile** cadastra o asset, cria as configurações ausentes e habilita a camada. **Save variant prefab** exporta o prefab e sua mesh. Em **Props**, confira o perfil e use **Regenerate props** com o terreno já gerado.

Em **Distribution**, o diagnóstico mostra candidatos, aceitos, densidade real, rejeições, assets e biomas. Cada descarte conta uma vez. **Combined filters** indica regras que falharam por razões distintas. O overlay **Props** marca até 3.000 pontos. **Max Instances** limita o total por perfil no mapa (0 desativa o limite). **Placement Passes** permite de 1 a 6 rodadas. As reservas só podem completar a meta do perfil e continuam sujeitas a todas as restrições. A meta pode ficar abaixo do solicitado.

**Fluxo manual**

1. Em **World Editor → Assets**, crie ou selecione uma **Asset library**. **Create Definition** adiciona a definição à biblioteca selecionada. Para reaproveitar outra, use **Add definition to library**. Mantenha IDs únicos ao duplicar assets.
2. Escolha **Prefab** e preencha Prefabs, ou crie um **Geology generator** e use **Assign generator to definition**. Shape oferece Rock, Formation e Column. Ajuste dimensões em metros, lados, segmentos, deformação e angularidade. A seed da definição e o índice determinam a variante. Materials alterna materiais compartilhados por variante. Sem essa lista, Surface fornece o material de mesh. Default mantém os colliders de prefabs e usa uma caixa nas meshes.
3. Escolha **Variant** a partir de 1 e clique em **Generate / refresh variant**. **Save variant mesh** salva uma cópia e a adiciona a Meshes. Mude Source para **SavedMeshes** para usar as cópias. O modo Procedural cria uma mesh por variante utilizada e a compartilha até limpar ou regenerar os props.
4. Em **Props**, habilite **Generate props**, crie um **Prop profile** com a biblioteca selecionada e use **Add selected definition as rule**. Para escolher por tag, deixe Asset vazio e preencha Tag. O peso compara regras elegíveis. A lista Surfaces vazia aceita qualquer solo. Minimum Weight é o peso mínimo de uma das superfícies. Water consulta os volumes gerados. Depth usa o nível de referência do mundo.
5. **Density** indica a meta por 1.000 m². Com uma rodada, esse número corresponde às tentativas antes dos filtros. **Clustering** zero distribui uniformemente e valores maiores concentram candidatos em manchas de tamanho Cluster Size em metros. Spacing mede distância horizontal entre pivôs e usa o maior valor do par. Slope e Yaw usam graus. Offset é vertical em metros. Use prefabs ambientais estáticos com o pivô na base.
6. Use **Assign to biome or world default** com o bioma desejado ou deixe o campo vazio para o padrão. Gere o mundo. **Regenerate props** reaplica regras ao terreno e às superfícies atuais. **Clear props** limpa somente essa camada. Depois de repintar o terreno, regenere os props para aplicar os novos filtros.

Para criar outro gerador, derive de `PropMeshGenerator`, adicione `CreateAssetMenu` e implemente `Build(Mesh destination, uint seed)`. Preencha a mesh recebida com vértices, índices, normais e UVs, com +Y para cima. Atribua o asset no campo Generator. Não destrua a mesh recebida.

`WorldManager.Props` permite consultar ID local (célula e candidato), asset, variante, posição, instância e `HasTag`. A distribuição é síncrona, limitada a 250.000 candidatos por mundo. Os pivôs respeitam espaçamento entre chunks, mas volumes de modelos grandes podem se cruzar. Não há streaming.


## Conteúdo importado e organização

Em **Surfaces → Edit from surface library**, escolha uma superfície. Em **Surface**, atribua um TerrainLayer e um material existentes. **Imported maps & shader** expõe os Inspectors nativos para albedo, normal, máscara, metallic, smoothness e offset conforme o shader. **Metres** define a repetição no terreno. Edite as referências da mesma superfície para manter as regras e os pesos. Atualize **Regenerate surfaces** e depois **Regenerate props** se houver filtros de superfície.

- Runtime em `Assets/Scripts/Enviroment/World` com Biomes, Terrain, Liquids, Surfaces, Assets e Props. Os pontos de entrada e utilitários compartilhados permanecem na raiz.
- Editor em `Assets/Editor/World` e testes em `Tests` dentro dela.
- `Assets/Blueprints/Sandbox` mantém Lagoon e Nereida na raiz. Perfis auxiliares ficam em Settings, Props e Surfaces, com arte em Textures, Materials e Prefabs.
