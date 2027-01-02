# Construção modular

[Guia de montagem, Wiring e validação](Wiring.md) · [Mapa técnico](Architecture.md)


## Experimentar

**Docs** abre este guia. **Guide & catalog** mostra a sequência e o acesso ao wiring. Para cadastrar um prefab, escolha-o em **Prefab** e use **Add prefab to catalog copy**. Salve o novo Model Set e depois o blueprint. **Inspect Model Set** edita o catálogo selecionado, inclusive quando compartilhado.

1. Em Edit Mode, abra **Tools → Deep Waters → Construction**. Selecione **Nereida** no campo Blueprint e use **Save copy** para editar um asset independente. **New** começa vazio e aproveita o catálogo selecionado. Se necessário, escolha **Model Set → Nereida Models**.
2. Deixe a janela ao lado da Scene View. Em **Edit**, selecione um módulo e use **Target cell** com **Move** ou **Duplicate**. **Rotate 90°** gira sobre a âncora. Para proteger aberturas, o construtor recusa mover módulos com cortes, conexões manuais ou Moonpools. Use **Reset connection** para remover uma conexão manual. Props são independentes da peça.
3. Escolha **Top**, andar 0 e **Interior**. **Both** posiciona as representações lado a lado na prévia. O editor mostra um Node de cada vez nas coordenadas dele. Na cena os referenciais vêm dos Transforms da instância.
4. Escolha Cabin no catálogo do Nereida e clique nas células. Verde indica espaço livre, vermelho indica ocupação. Quarter turns gira a ocupação e as portas em passos de 90 graus. Cancele com Escape para selecionar uma célula existente. Marque ou desmarque **Open to** para cada vizinho compatível.
5. Escolha o destino do Prop e clique no catálogo. O contorno indica a caixa de colocação. Clique para confirmar e use as alças ou campos locais. Para editar posição e rotação de um Node use Node offset e Node rotation. O botão + cria outro Node na origem, ajuste seu deslocamento para evitar coincidência entre Nodes.
6. **Apply** copia o rascunho ao asset em memória e o marca para gravação. **Save Blueprint** também grava o asset em disco. **Revert** recarrega o último estado do asset em memória, incluindo Apply. Use Undo para desfazer uma aplicação já feita. O editor usa Undo/Redo da Unity. Salve antes de recompilar scripts ou entrar em Play.

Use **Validate** e **Save Blueprint**. Em uma cena isolada, **Test instance** posiciona a raiz na origem e a cabine 500 m abaixo. A geração ocorre em Play. Marque **Static** para dispensar o componente de submarino. A criação da instância aceita Undo.

## Construção no sandbox

Abra **Assets/Scenes/Sandbox.unity**, entre em Play e pressione **B** fora do console. O modo de edição pausa o sandbox local e libera o cursor. **Esc** retorna ao jogo mantendo o rascunho. Para sessões sem veículo, atribua um **Builder Template** a Runtime Builder. O catálogo e os líquidos vêm desse modelo ou do submarino inicial.

1. Edite a cópia atual ou use **New**. O plano mostra o Node e o andar ativos. Escolha o lado e uma peça. Clique para instalar. O botão direito cancela a ferramenta. Arraste com o botão central e use a roda para zoom. **Snap** e **Height** usam metros. O centro da célula corresponde à altura zero de cada andar.
2. Clique na peça ou use **List all props**. **M** move, **R** gira, **Ctrl+D** duplica para outra posição e **Delete** exclui. Para conectar salas selecione uma face e **Open connection**. **Cut paired passage** gera cortes e portais numa face externa livre. Use o editor para dimensões personalizadas e Moonpools.
3. Na Prop, ajuste posição, escala, orientação e os campos expostos da função. Para ligar uma alavanca a um motor, selecione **From · Value**, mude para Exterior, selecione o motor e clique em **Connect → TargetPower** com operação Set. Para ligar um botão, escolha **From · Pressed**, operação Toggle e **Connect → Active**. O painel só oferece destinos válidos. **Save copy** grava um novo arquivo JSON em `Application.persistentDataPath/Blueprints`. Digite o mesmo nome em **Load**. Use outro nome para gravar outra versão.
4. **Validate** verifica o rascunho. **Deploy** substitui a estrutura e reposiciona o jogador nos spawns do sandbox, sem gerar o mundo outra vez. **Static structure** permite instalações fixas. Para começar dentro, marque **Spawn inside**, selecione uma sala no Node da cabine e use **Center on selected module**. Ajuste os pés se houver obstáculos. Posição do jogador, estado físico e opções de sessão ficam fora do arquivo lógico.

O arquivo precisa de catálogo compatível. Referências de sonar a Transforms da cena não são exportadas. A prévia em runtime é uma planta esquemática. Use o editor para remonte em superfícies travadas, grupos avançados e a prévia 3D. **Revert**, **Load** e **New** substituem o rascunho atual.

## Interação física

Botões e alavancas usam a ação Interact (E) sem abrir instrumentos. Durante a pilotagem, segure Observe (botão direito), mire no controle e pressione **F**. Mantenha pressionado para mover uma alavanca analógica. Em **CommandConsole**, **Panel Binding** aceita caminhos do Input System e pode ficar vazio. **Hide Instruments** oculta o HUD da sessão. Esc libera o comando. **PanelControl.onValueChanged** expõe o valor local a componentes do prefab.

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

Em **Portals**, clique na posição local desejada ou no ponto ciano da cena. **F** enquadra o ponto e **Go to** seleciona a outra ponta. Em anchors livres, **Match local position** sincroniza a posição relativa no Node, inclusive ao usar W. Desmarque para separar as posições. Reativar copia a posição selecionada para o destino. A orientação permanece independente. Alterar as dimensões do portal atualiza as duas pontas. Em pares criados pelo corte, use **Edit linked opening** para reposicionar e redimensionar as duas pontas junto à geometria. Em conexões antigas com posições diferentes, a sincronização só começa após sua confirmação. Pontos no mesmo lado permanecem independentes.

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

Cada lado usa uma malha com submalhas por material. O exterior omite as faces entre vizinhos por padrão. Os BoxColliders representam os painéis sólidos. O deslocamento de líquido usa volumes separados. O interior usa faces voltadas para dentro com colliders de espessura Wall Thickness. Divisórias fechadas têm uma face para cada ambiente. Um prefab exterior ou Interior Prefab substitui a geometria procedural e os colliders daquele lado da Part. O pivô deve ficar no centro da âncora. Forneça as aberturas e os colliders apropriados no prefab. Não há recorte automático de modelos personalizados.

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


## Corte contínuo

1. Em **Tools → Deep Waters → Construction**, configure primeiro o tamanho das células. Selecione uma Part, a representação e a face. Clique em **Add cut** ou **Edit cut**.
2. Na Scene View, mova pelo centro ou arraste cada quadrado para ajustar uma extremidade. **Handle snap** oferece movimento livre, passo em metros ou bordas das tiles. O último zera a margem. O deslocamento numérico usa o centro da face inicial e os eixos positivos do Node.
3. Exemplo para três tiles de 4 m em X, começando na primeira e com parede frontal de 3 m de altura. Use Offset (4, 0) e Size (10, 2). O corte atravessa as duas emendas. Para testar a rejeição remova a terceira tile antes de começar.
4. Ciano indica o vão, verde translúcido os painéis e caixas restantes, vermelho um corte inválido. A prévia sobrepõe o desenho à malha confirmada. **Inspect in main scene** permite escolher uma instância pelo seletor **Scene context**. Use **Open Scene View preview** para voltar. Não são gerados objetos na cena real.
5. **Confirm opening** grava no rascunho. **Cut both sides + create portal pair** cria o par associado. **Cancel preview**, Escape ou botão direito descartam a edição. Use Undo/Redo, Apply e Save Blueprint. Remover o corte fecha as faces e desativa os anchors associados. Remover um anchor mantém o corte.

Uma abertura ocupa um retângulo de faces procedurais coplanares no mesmo Node. Cada face admite um único recorte. As tiles atingidas precisam ter a mesma condição de vizinhança. Pisos perpendiculares continuam independentes. O editor protege o espaçamento da grade enquanto existem cortes. Blueprints antigos conservam suas âncoras livres. Para vinculá-las explicitamente, remova os anchors antigos e crie o par pelo corte. A moonpool usa a mesma subdivisão do piso e mantém a edição própria de plataforma e água.

## Configurar antes de instanciar

Abra **Tools → Deep Waters → Construction**. Escolha um Blueprint e use **Save copy**. Para o primeiro teste use Nereida. Há dois caminhos de configuração.

### Prop reutilizável

1. Com um blueprint e Model Set selecionados, abra **Guide & catalog**. Escolha Primitive, Size em metros e Material. Use **Create primitive in catalog copy**. Para um prefab importado ou salvo pelo World Editor, use **Prefab → Add prefab to catalog copy**. Escolha o arquivo do catálogo. O original fica intacto.
2. Coloque o modelo de **Build → Props** em um Node. Selecione um único lado, Exterior para sonar. Em **Edit**, use **Edit components** para configurar o modelo e **Function** para funções registradas. Veja os passos abaixo.
3. Clique **Save as reusable prop** e escolha um nome de arquivo para o novo catálogo. O nome também identifica a nova entrada. A prop selecionada passa a usar essa definição. O modelo, as funções e seus padrões são reutilizáveis. A posição, a escala de colocação, as conexões de Wiring, os portais e os destinos externos ficam no projeto da estrutura. Revise grupos e selecione novamente fontes externas em cada instalação.
4. Use **Save Blueprint**. Para reutilizar em outra estrutura selecione o mesmo Model Set. Instale novamente a entrada em Build. Cada instalação recebe uma cópia dos valores. Alterações posteriores nos padrões não atualizam automaticamente as funções já instaladas.

### Funções estruturais e teste com dois sonares

1. Em **Build → Devices**, escolha um lado e instale o dispositivo. Em **Edit**, selecione a prop na árvore ou Scene View. Para acrescentar outra capacidade escolha **Function → Add function to fixed prop**. As funções precisam de uma prop fixa de um só lado. Câmera, sonar e propulsor usam o exterior.
2. Escolha **Edit function**. Modifique os campos, inclusive os grupos recolhidos. A seta de retorno restaura o campo marcado e o ponto indica grupo modificado. **Reset function settings** repõe a configuração da função mantendo identidade, grupos, vínculos de monitor e porta. Remover a função também afeta referências. Use Undo para desfazer.
3. Para o sonar A, mantenha Active ligado e Broken desligado. Abra **Detection**, ligue **Directional Ping**, escolha **Direction Mode → Local Direction**, Local Direction (0,0,1), Emission Angle 60° e Range 150 m. Desmarque **Auto Ping**. Use a rotação da prop para apontar. Ajuste Classification pelo campo Classifier e a aparência em Display. Resolution da função é a resolução da imagem. Detection → Resolution controla a quantidade de raios.
   - Se houver prefab, escolha **Ping Origin**, **Direction Reference** e **Target Transform** em Detection. Default usa o comportamento original. Para mirar num filho, selecione Direction Mode → Target Transform e indique o filho em Target Transform. Use nomes distintos entre irmãos e evite barras. Após renomear ou trocar o modelo, reatribua os caminhos que Validate indicar.
4. Use **Duplicate**, reposicione e escolha a função Sonar da cópia B. Desmarque Directional Ping e ligue Auto Ping com Ping Interval 3 s. O intervalo é mínimo e aguarda o emissor livre. O sonar A ainda aceita **Ping** do console ou **Button.Pressed → Sonar.Ping**, operação Pulse. Em SonarMonitor escolha **Source**.
5. Em **Wire from here** ou **Wire to here** complete origem, destino e operação em Wiring. Use **Confirm connection**. Confira **Validate → Save Blueprint**, reabra o asset e teste em **Test instance** ou [Sandbox](Sandbox.md). [Mais exemplos de ligação](Wiring.md). Em Play Mode, B deve emitir sozinho após o intervalo e A deve aguardar o comando e emitir dentro do cone. Se ambos responderem ao botão, confira os destinos em Wiring.

| Função | Teste inicial |
|---|---|
| Door | Open define a posição lógica inicial, Locked bloqueia interação. Portal seleciona a passagem no mesmo lado. Use modelo com BoxCollider. Não há parâmetro de velocidade ou trajetória. |
| Camera | Field Of View 70°, Initial em graus, Lock Y desligado para girar, Minimum e Maximum limitam o arco. Configure Resolution, Refresh Rate, Near, Far e Mask. Em CameraMonitor escolha Source. |
| Ballast | Capacity 1 m³, Initial e Target 0,5 para começar e manter metade, Fill Rate e Empty Rate 0,1 m³/s. Density e Center influenciam massa e equilíbrio. |
| Indicator | Minimum 0, Maximum 1, Initial 1 e Color. Ligue Value para a barra ou Active para visibilidade. |
| BinaryLever e Button | Initial 0 ou 1, Color, Cooldown em segundos. Mode é do botão. Angles e Axis orientam a alavanca. Configure grupos ou Wiring separadamente. |
| CommandConsole | Reach em metros, Panel Binding e Hide Instruments. Use + Control group e + Device para comandos da ponte. Não há um segundo Inspector de Bridge. |

### Componentes de prefabs

1. Em Edit escolha **Prop components** na prop, **Interior components** ou **Exterior components** no módulo, ou **Structure equipment** para um objeto filho da raiz exterior. Em **Prefab**, selecione um prefab do Project. Quando o catálogo já fornece modelo, ele aparece como padrão. Uma prop sem modelo usa uma primitiva até receber prefab. Num módulo procedural o equipamento é adicional e conserva os painéis.
2. Entre em **Edit components → Object**, escolha raiz ou filho, inclusive inativo. Escolha **Component** ou digite Light em **Add component** e use **Choose & add**. Para uma primitiva escolha a raiz para iluminação e o filho para Renderer ou Collider. Sem prefab no módulo, o editor começa com um objeto vazio. **Remove component** atua na cópia. Marque Enabled e ajuste Type, Color, Intensity, Range e Spot Angle conforme o tipo. Use o menu contextual da propriedade para Revert quando disponível ou **Revert component** para retornar à versão aberta. **Cancel** descarta a sessão.
3. Clique **Save variant**, escolha um arquivo novo e depois **Save Blueprint**. A variante nasce como asset separado. **Restore prefab** retira a referência personalizada. Editar uma cópia pelo mesmo fluxo cria outra variante. Alterações diretas no Project em materiais e outros assets compartilhados afetam todos os consumidores. Reverter o blueprint não apaga arquivos exportados.

### Persistência e limites

FunctionForm apresenta uma raiz serializada visível para DeviceSettings, mantendo os IDs fora do formulário. A Placement armazena as funções por SerializeReference. StructureComponent instala depois de construir as representações e resolve dispositivos pelo registro local. O sonar recebe Detection antes do primeiro Update. EquipmentPrefab armazena o prefab e sua chave. A Unity instancia os dados da variante já configurados, com referências internas, listas e eventos persistentes do prefab. O editor usa cena temporária e InspectorElement. Não use Apply do menu de prefab para ajustes individuais. Scripts ExecuteAlways e botões de Inspectors personalizados podem ter efeitos próprios. Referências e eventos já ligados dentro do prefab acompanham a variante. Se o seletor nativo não mostrar os filhos, configure o vínculo no Prefab Mode de uma cópia. Não há vínculo de cena entre variantes. Para conectar props diferentes use Wiring ou seletores de dispositivo. Não atribua Transforms temporários da prévia ao sonar.

O Runtime Builder preserva variantes pelo catálogo do blueprint usado como modelo. O JSON requer o mesmo modelo com as variantes, sem referências de cena do sonar. Ele permite ajustar Auto ping, Directional, Cone, Interval e Range. A criação de variantes e edição completa de componentes requerem o editor. Para acrescentar componentes convencionais basta fornecê-los num prefab. Novas funções com portas próprias ainda precisam de integração com DeviceSettings e o registro.
