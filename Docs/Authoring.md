# Autoria visual em exercícios

[Índice](README.md) · [Valores e unidades](Configuration.md)

Crie uma pasta **Assets/Custom** no Project para guardar conteúdo próprio. Use **Tools → Deep Waters → World Editor** em Edit Mode. Os seletores circulares permitem escolher assets sem arrastar. **Edit asset** seleciona o objeto editado. Só os comandos de associação e os campos de referência determinam quem vai usá-lo. As alterações nos Inspectors afetam o asset selecionado. Salve com **File → Save Project**.

## 1. Primeiro mundo plano

**Requisito** — Projeto com o modelo Lagoon original.

1. Em **Getting Started**, escolha **Flat Sandbox → Create preset** na barra superior. Salve como Plano. Mantenha as dimensões para o primeiro teste do submarino.
2. Em **World**, digite uma Seed como Oficina01 e confirme com Enter. Confira Dimensions, Chunk Size e Resolution. Deixe Generate Props desligado.
3. Use **Validate → Generate**. Ative Scene grid and limits, observe na Scene View e compare com Liquids desligado na barra de visualização. Esse filtro só esconde as guias.
4. Para mudar o relevo sem perder o plano, use **Duplicate** na barra superior e nomeie a cópia Recife. Use **Regenerate** após alterações gerais.

**Resultado** — Plano permanece salvo, com altura constante e sem obstáculos ambientais. A prévia não é salva na cena.

## 2. Dois biomas e uma divisa

**Requisito** — Recife com Dimensions de pelo menos 2 × 1 e Generate Liquids ligado.

1. Em **Terrain**, deixe Mode em Procedural. Use **Create asset**, salve como Banco e ajuste Baseline para 0,7. Não use Set world algorithm se quiser manter o fundo global.
2. Em **Biomes → Create and add to world**, salve Raso. Escolha uma Map Color e clique **Use selected Terrain noise**. Crie outro bioma, Fundo, com cor distinta e Terrain vazio para herdar o ruído global. Mantenha os filtros amplos. Para reaproveitar outro perfil use **Associate existing biome**.
3. Em **Biomes → Overrides**, crie duas entradas. Use Cell (0,0) com Raso e (1,0) com Fundo. Deixe Replace Liquids desligado. Sem essas entradas a distribuição depende da seed e dos pesos.
4. Em **Terrain → Edges**, adicione Cell (0,0), North desligado, Transition Factor 0 e Width 16. Gere com Biomes e Transitions visíveis. Experimente Factor 1 e regenere. O primeiro caso mantém diferenças de cota. O segundo aproxima as bordas.
5. Opcionalmente importe para o Project um TerrainData com seu .meta ou use o TerrainData de um Terrain existente. Em **Biomes**, selecione Raso, expanda Tiles, adicione uma entrada e atribua Data. Comece com faixas amplas. Em **Terrain** use Hybrid e valide. Prebaked requer cobertura de todos os chunks.
6. Confira Liquids em cada bioma. Um bioma novo herda a lista inicial do mundo. Para trocar a água escolha um Liquid em **Liquids**, volte ao bioma e clique **Use selected Liquid in first volume**. Para variar apenas a cor preserve Liquid e edite Visual Override. Use Footprint completo, Levels do fundo até 0 e evite duplicar volumes. Valide e regenere.

**Resultado** — Duas células com cores identificáveis, piso procedural ou tile compatível e água configurada localmente. Para um mundo seco desligue Generate Liquids.

## 3. Solo próprio

**Requisito** — Mundo selecionado e uma textura importada opcional.

1. Execute os passos de [Surfaces](World.md#surfaces) em uma biblioteca própria. Para areia, escolha Sand com resolução 256, gere a prévia e salve. Confirme a superfície antes de aplicar.
2. Para substituir a imagem, importe um PNG no Project, defina Wrap Mode Repeat e clique Apply no Inspector. Em **Saved or imported** selecione o PNG e use **Apply to selected layer and material**. Para uma normal, configure Texture Type Normal map no importador.
3. Abra **Imported maps & shader** para editar TerrainLayer e material. Use uma regra com peso 1 e filtros amplos, associe o perfil ao mundo ou ao bioma. Use **Regenerate surfaces** em uma prévia existente. Se trocou biomas, gere novamente o mundo.

**Resultado** — A pintura usa a nova imagem mantendo a regra. Se continuar sem pintura confirme a associação do perfil, a regra e o material do Terrain compatível com o pipeline.

## 4. Rocha procedural e modelo importado

**Requisito** — Uma cópia de Plano. Para começar sem regras herdadas, em **Props → Prop profile** use **Create Prop profile** e **Assign to biome or world default** com Optional biome vazio.

1. Em **Assets**, escolha Column em Generator e **New procedural asset**. Salve Pilar. Abra Definition e Geology generator. Use Dimensions (2,3,2), Variants 4 e uma tag como mineral. Atribua um material URP em Materials ou uma Surface com Mesh Material.
2. Em Variant (1-based), escolha 1, clique **Generate / refresh variant** e gire a prévia. Repita com 2. **Reroll only this variant** troca apenas a variante atual. Atualize a prévia após editar antes de exportar. **Save variant mesh** guarda geometria. **Save variant prefab** cria um objeto reutilizável na construção.
3. Clique **Register in library + add to prop profile**. Em **Props**, confirme uma única regra para Pilar. O registro pode criar a biblioteca. Execute o exercício 5 antes de cadastrar outro tipo para observar a população isolada.
4. Para um segundo tipo, importe um FBX ou prefab no Project. Se precisar editar componentes de um modelo importado, crie uma variante de prefab na Unity. Em **Assets → Prefab or model** escolha o recurso e use **Create from prefab or model**. Confira Source, Prefabs e Collision. Use **Open source prefab** para editar um prefab compartilhado. Prefira objetos estáticos com pivô na base.
5. Registre a definição como no passo 3. Em **Props → Edit asset from rule** escolha uma regra para voltar à definição. Para referências por tag use **Assets → Edit from library**.

**Resultado** — Definições reutilizáveis no perfil. A biblioteca guarda os recursos elegíveis, cada regra escolhe uma definição ou tag e cada objeto na prévia é uma instância temporária.

## 5. Controlar e diagnosticar população

**Requisito** — Perfil atribuído com uma ou duas regras do exercício 4 e Generate props ligado.

1. Em **Props**, use Density 2, Placement Passes 2, Max Instances 100, Clustering 0 e Spacing 3. Comece com Weight 1, Water Any, Surfaces vazia e Slope de 0 a 90 em cada regra. Gere o mundo.
2. Ative a guia visual Props e abra **Distribution**. Compare candidatos, aceitos e motivos de rejeição. Com um tipo pode haver muitas instâncias. Com dois, tente pesos 3 e 1. A proporção é probabilística entre opções elegíveis.
3. Para manchas use Clustering 0,75 e Cluster Size 35. Clique **Props → Regenerate props**. Compare as contagens. Se o total parar em 100, revise Max Instances. Para falhas de superfície verifique a pintura e Minimum Weight. Para espaçamento, compare a escala do modelo com a distância entre pivôs. Teste uma restrição por vez antes de aumentar as tentativas.

**Resultado** — O relatório permite comparar a distribuição com a mesma seed sem refazer a geometria.

## 6. Estrutura, submarino e instrumentos

**Requisito** — Nereida, cena isolada e, opcionalmente, o prefab de Pilar.

1. Em **Tools → Deep Waters → Construction**, selecione Nereida e use **New** para começar com o catálogo. Coloque duas Cabin adjacentes conforme [Construção](Construction.md#experimentar). Em **Guide & catalog**, selecione o prefab e use **Add prefab to catalog copy**. Salve o catálogo em Custom, selecione a nova prop e posicione na Scene View. Use Validate, Save Blueprint e Test instance com Static ligado. Entre em Play para ver a estrutura.
2. Saia de Play. Para um submarino equipado selecione Nereida e **Save copy**. Preserve os Nodes, a cabine e os propulsores. Em Edit selecione o Sonar externo, abra Detection e use Range 150 m. Confira Source do SonarMonitor. Para uma nova ligação instale um Button interno e conecte Pressed a Ping do Sonar com Pulse conforme [Wiring](Wiring.md#construir-sem-arrastar-entre-janelas).
3. Valide, salve e selecione outro Blueprint. Reabra a cópia e verifique a ligação. Para testar na cena isolada use Test instance com Static desligado e confira os componentes físicos. Para pilotar use a sessão abaixo. Arquivos JSON do construtor em Play usam [Save copy e Load](Construction.md#construção-no-sandbox).

**Resultado** — Um blueprint estático e outro móvel editáveis, com referências independentes de posicionamento. O catálogo continua compartilhado até criar uma cópia.

## 7. Pilotar com conteúdo personalizado

**Requisito** — Perfil com água, espaço livre para o casco e cópia equipada do exercício 6.

No World Editor use **Open Sandbox**, confira World profile e clique **Assign profile**. Em **Spawn & limits**, atribua a cópia a Submarine em Structure Spawn Point. Confira Start Inside, posições e camadas. Use **Play sandbox**, mire o console e pressione E. Teste Ping, W e Esc. Se o spawn falhar ajuste X/Z e Vertical Offset conforme [Sandbox](Sandbox.md). Salve uma cópia da cena se quiser preservar a cena distribuída.

**Resultado** — O sandbox gera o perfil escolhido em runtime e usa o blueprint selecionado. A prévia do World Editor é descartada ao entrar em Play.
