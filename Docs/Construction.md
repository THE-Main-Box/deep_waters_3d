# Construção modular

## Experimentar

1. Abra `Assets/Scenes/ConstructionTest.unity` e pressione Play. A geração ocorre no início da execução. A câmera enquadra o interior perto de Z = 0 e o casco perto de Z = 30. Use a Scene View para inspecionar os volumes por dentro.
2. Saia de Play. Abra **Tools → Construction**. Pelo seletor circular de Blueprint escolha **AntiqueSubDemo**. Deixe a janela ao lado da Scene View. A prévia abre em um estágio isolado. Para experimentar sem alterar o exemplo, duplique o asset antes de editar e atribua um ID próprio.
3. Escolha **Top**, andar 0 e **Interior**. **Both** posiciona as representações lado a lado na prévia. O editor mostra um Node de cada vez nas coordenadas dele. Na cena os referenciais vêm dos Transforms da instância.
4. Escolha Room no catálogo e clique nas células. Verde indica espaço livre, vermelho indica ocupação. Long hall ocupa dois espaços. Quarter turns gira a ocupação e as portas em passos de 90 graus. Cancele com Escape para selecionar uma célula existente. Marque ou desmarque **Open to** para cada vizinho compatível.
5. Escolha o destino do Prop e clique no catálogo. O contorno indica a caixa de colocação. Clique para confirmar e use as alças ou campos locais. Para editar posição e rotação de um Node use Node offset e Node rotation. O botão + cria outro Node na origem, ajuste seu deslocamento para evitar coincidência entre Nodes.
6. **Apply** copia o rascunho ao asset em memória e o marca para gravação. **Save Blueprint** também grava o asset em disco. **Revert** recarrega o último estado do asset em memória, incluindo Apply. Use Undo para desfazer uma aplicação já feita. O editor usa Undo/Redo da Unity. Salve antes de recompilar scripts ou entrar em Play.

A cena ConstructionTest usa o conteúdo salvo de AntiqueSubDemo. Enable Physics fica desligado nessa cena de construção para manter o modelo na posição de inspeção.

## Controles na Scene View

| Entrada | Ação |
|---|---|
| Esquerdo | Colocar ou selecionar |
| Direito ou Escape | Cancelar ferramenta ou seleção sem remover objetos |
| Meio / Shift + meio | Deslocar / orbitar |
| Scroll | Zoom nativo |
| W / E / R | Mover / girar / escalar o Prop |
| F ou Frame | Enquadrar seleção ou Node |
| Delete / Backspace | Remover seleção fora de campos em edição |
| Ctrl + D ou Cmd + D | Duplicar o Prop selecionado e selecionar a cópia |
| Top / Perspective | Superior ortográfica / perspectiva |

**Floor** escolhe a camada de edição, sem ocultar os demais andares. A seleção estrutural usa o raio da vista contra o plano desta camada. Em modo de seleção, o editor tenta identificar o objeto renderizado pelo seletor nativo da Unity. Se ele não resolver um Prop, o editor testa os colliders ativos dos Props no raio, ignorando triggers. Em **Node, grid and placement**, **Place at center** usa o raio pelo centro da vista para colocação. **Crosshair** desenha a mira. O plano dos Props é o piso do andar com compensação de metade da altura estimada. Para fixação lateral ou no teto ajuste o Transform após colocar. **World handles** alterna os eixos de posição e rotação entre mundo da prévia e objeto. Escala segue os eixos do objeto. Snap X, Y e Z definem respectivamente metros, graus e incremento de escala em coordenadas locais. Zero desliga cada ajuste. Os atalhos ficam em ConstructionWindow, sem acessar o Input System de gameplay.

## Fluxo do editor

Use **Build** para colocar peças e objetos, **Edit** para a hierarquia e o Inspector da seleção e **Portals** para os pontos de passagem. Selecionar um objeto na cena abre o painel correspondente. O deslocamento entre as duas visualizações em Both é apenas de apresentação.

Para atravessar o casco, selecione uma peça em **Edit**, escolha Interior ou Exterior e uma direção em **Faces & openings**. Use **Add cut • rectangular opening** e ajuste as dimensões. **Confirm opening** altera o lado escolhido. **Cut both sides + create portal pair** grava o recorte nos dois lados, cria dois pontos com normais opostas e os conecta. Para um recorte existente use **Create portal pair from cut**. A operação requer uma face externa livre, sem vizinho, sem prefab personalizado e sem outra âncora no mesmo centro. Para água e plataforma use **Add moonpool**.

Em **Portals**, clique na posição local desejada ou no ponto ciano da cena. **F** enquadra o ponto e **Go to** seleciona a outra ponta. **Match local position** sincroniza a posição relativa no Node, inclusive ao usar W. Desmarque para separar as posições. Reativar copia a posição selecionada para o destino. A orientação permanece independente. Alterar as dimensões do portal atualiza as duas pontas. As âncoras não deslocam nem redimensionam os cortes da geometria. Em conexões antigas com posições diferentes, a sincronização só começa após sua confirmação. Pontos no mesmo lado permanecem independentes.

## Seleção e edição de Props

Em **Edit → Hierarchy**, abra um Node e expanda **Parts**, **Props** ou **Portals**. As Parts mostram o nome e a âncora. Os Props mostram nome, ID abreviado e lado. Passe o cursor sobre a linha para ver o ID completo. Clique para ativar o Node e selecionar. A prévia muda para o lado do Prop se ele estiver oculto. Em Both, clicar na cópia externa posiciona as alças nessa cópia. O contorno amarelo acompanha a seleção. **F** enquadra os limites do conjunto.

Escolher um tipo em **Build** ativa a colocação temporária. Clique no mesmo tipo, em **Stop placing**, com o direito ou pressione Escape para cancelar. Em modo de seleção, um clique vazio limpa a seleção. Ao clicar em uma célula ocupada, o Inspector passa a mostrar a Part.

Para duplicar, use **Duplicate** ou Ctrl + D. O novo ID começa com o mesmo Transform e lado. Use W para separar a cópia. Para remover, use **Delete Prop**, o menu de contexto da linha ou o teclado. A operação remove o registro do Node e suas duas representações quando aplicável. Undo e Redo funcionam no rascunho. Grave com **Save Blueprint** antes de fechar. Revert pode restaurar itens excluídos que ainda não foram aplicados.

**World handles** usa o mundo da prévia para as alças e campos de posição e rotação. O deslocamento de apresentação de Both é descontado ao gravar valores locais. A escala sempre é local. O snap é calculado nos dados locais do canal editado. Mover um Prop não arredonda sua escala ou rotação.

## Dados e catálogo

Crie assets no Project por **Create → Construction → Model Set** e **Internal External Structure Blueprint**. Use o seletor de objetos para associar Models ou escolha Model Set na janela. Defina nome e ID do blueprint no Inspector. Use IDs únicos e estáveis ao duplicar assets. As cópias geradas em runtime compartilham referências de catálogo, materiais e prefabs. Edite as listas de construção pela ferramenta e mantenha o catálogo estável durante uma sessão.

- **StructureComponent** clona o blueprint. Cada Node tem ID, posição e rotação relativas, Parts, Props, acessos e conexões explícitas. A ocupação usa dicionário esparso por Node. O mesmo endereço pode existir em Nodes diferentes.
- **Part** ocupa a lista Footprint do tipo, em células relativas à âncora incluindo (0,0,0). Cell Size define dimensões em metros. A colocação salva a ocupação rotacionada. Evite mudar o footprint de um tipo já colocado. Crie outro ID para uma forma incompatível.
- **Ports** usa norte +Z = 1, leste +X = 2, sul −Z = 4, oeste −X = 8. A conexão estrutural é derivada da ocupação e compatibilidade recíproca. O interior abre quando ambos os tipos permitem por padrão ou há uma passagem configurada. Células horizontais da mesma Part comunicam por padrão. Entre andares, Allow Vertical apenas autoriza configurar a abertura. Remover uma Part limpa seus vínculos e preserva os Props.
- **Prop** usa um ID por instância e Transform local livre. O Node contém o registro único, inclusive no destino Both. Configure Primitive, Size e Material no catálogo ou selecione um prefab, cujo tamanho real depende do modelo. Use Size como referência para a caixa de prévia de modelos personalizados.
- **Access** é um registro na lista do Node no Inspector do blueprint. Defina um ID por ponto, lado Interior ou Exterior, posição, rotação, dimensões em metros e linkedId correspondente no mesmo Node. Para obter a posição global use TransformPoint na representação indicada. Os registros não abrem furos nem transferem entidades. Edite esses dados com o rascunho fechado.

## Geração e uso em cena

Selecione um objeto vazio. Em **Add Component** escolha **Structure Component**, ou **Submarine Component** para incluir a composição naval. Selecione o blueprint pelo círculo. Crie dois objetos vazios separados e atribua Interior Origin e Exterior Origin pelo seletor. Um campo vazio usa o próprio Transform. Separe as origens para evitar colisões coincidentes. Em Play, consulte Structure.Instance após Start.

Cada lado usa uma malha com submalhas por material. O exterior omite as seis faces que encontram vizinhos e usa um BoxCollider por célula ocupada. O interior usa faces voltadas para dentro com colliders de espessura Wall Thickness. Divisórias fechadas têm uma face para cada ambiente. Um prefab exterior ou Interior Prefab substitui a geometria procedural e os colliders daquele lado da Part. O pivô deve ficar no centro da âncora. Forneça as aberturas e os colliders apropriados no prefab. Não há recorte automático de modelos personalizados.

Exemplo após a geração, com uma referência chamada structure e o catálogo AntiqueSub.

```csharp
var data = structure.Instance;
var node = data.Nodes[0];
var lower = new Vector3Int(8, 0, 0);
node.AddPart(data.models, "room", lower);
node.AddPart(data.models, "room", lower + Vector3Int.up);
node.AddVerticalConnection(data.models, lower);
structure.RebuildNode(node);
var prop = node.AddProp(data.models, "crate", Side.Interior, new Vector3(32,-1,0));
node.SetPropTransform(prop.id, prop.position, Quaternion.Euler(0,45,0), Vector3.one);
structure.RefreshProps(node);
```

Use AddNode e RemoveNode de StructureComponent para manter os dois lados em runtime. BuildInterior e BuildExterior atualizam um lado. RebuildNode atualiza ambos e reaproveita Props com o mesmo ID. Generate descarta as edições locais e lê o asset novamente. A reconstrução estrutural recria os colliders e os prefabs estruturais do Node afetado. A manipulação de Props no editor atualiza só o Transform selecionado. Undo e Redo de Props reconciliam as instâncias dos Props sem reconstruir o casco. Edições estruturais reconstroem a prévia do Node ativo.

A primeira versão usa perfis retangulares. Não valida colisões entre Nodes, apoio dos Props ou compatibilidade geométrica dos prefabs. A estrutura genérica permanece sem física automática. O componente naval adiciona a física descrita abaixo.

## Revisão do editor e validação

A seleção anterior comparava o raio com caixas alinhadas aos eixos. Espaços vazios de um modelo podiam capturar o clique, e filhos com apenas colliders eram ignorados. Agora o seletor nativo resolve a geometria visível e a busca pelo ancestral identifica a instância. O teste alternativo por collider considera a forma física, que pode diferir da forma visual. A caixa amarela é somente um destaque.

A ferramenta antiga também perdia o lado clicado em Both, aplicava snapping aos três canais ao editar um só e reconstruía os painéis em qualquer Undo. A revisão mantém o lado selecionado, preserva os canais inalterados e identifica operações de Props na pilha nativa. O menu de contexto, o botão e os atalhos usam a mesma remoção lógica.

Os testes de edição em ConstructionTests cobrem a resolução de filhos aninhados com múltiplos colliders, a seleção a partir de uma malha filha, Escape, transformação, Ctrl + D, Delete, Backspace, proteção durante edição de texto, exclusão nos dois lados, Undo/Redo, preservação do collider estrutural, reconstrução e reimportação de um asset temporário. O teste de janela requer dispositivo gráfico. A execução automatizada dos comandos não substitui uma avaliação manual de órbita, precisão de arraste, sobreposição de objetos e ergonomia.

Na cópia isolada do projeto, uma verificação adicional enviou eventos de mouse à janela nas coordenadas do botão **Delete Prop**. O teste confirmou que a seleção, o registro lógico e o objeto da prévia foram removidos. A instrumentação para localizar o botão ficou apenas na cópia de testes.

## Física simples do casco

Antes de entrar em Play, habilite **Enable Physics** no **Submarine Component**. A opção vem ligada por padrão. Posicione o exterior em água livre, sem interseção com o terreno. O próprio Transform é a origem externa se Exterior Origin estiver vazio. Se as duas origens coincidirem, o interior é gerado 500 m abaixo em execução. Para escolher outro local, atribua Interior Origin pelo seletor. Use escala unitária.

No Model Set, abra **Parts → Room → Physics per part**. A configuração inicial usa massa de 43.200 kg e volume deslocado de 48 m³ por Room de 4 × 3 × 4 m. Em água de 1.000 kg/m³ isso dá flutuação positiva. Para testar equilíbrio submerso, use 48.000 kg por Room. Para afundar, experimente 50.000 kg. Altere o catálogo antes de Play ou chame RebuildNode para recalcular após ajustes. Os valores pertencem ao tipo e afetam todas as suas instâncias na próxima geração.

Cada Part soma massa e volume uma única vez, mesmo ocupando várias células. Os dois campos de contribuição permitem excluir um valor independentemente. Ao mudar as dimensões ou o modelo ajuste o volume manualmente. Center Of Mass é um deslocamento local em metros a partir da média dos centros das células da Part, rotacionado com a peça. O Node usa a média ponderada pela massa. Props não adicionam massa nominal. Colliders externos solidários ao corpo participam da estimativa geométrica de submersão.

O exterior recebe um Rigidbody e um LiquidInteractionComponent por Node com massa positiva. O integrador existente calcula empuxo, torque e resistência. RebuildNode preserva a pose de um exterior físico em movimento. Sem massa, um corpo já gerado fica cinemático e sem interação. Não adicione outro Rigidbody ao agrupamento lógico. O interior continua independente, sem pilotagem ou sincronização.

Janelas e vãos especiais podem ser modelados em pares de prefabs, com materiais e colliders próprios. Para um vão livre use caixas ao redor da abertura, sem um collider maciço atravessando-a. A abertura vertical entre células remove pisos e tetos internos, sem recortar a casca externa procedural. Não há preenchimento de compartimentos nem superfície de água interna automática.

Veja também [Aberturas, manipulação física, portais e moonpool](Passages.md).
