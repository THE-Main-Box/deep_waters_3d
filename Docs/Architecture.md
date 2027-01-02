# Arquitetura e extensão

## Onde editar

Os caminhos abaixo partem de **Assets/Scripts/Construction/**, salvo indicação explícita.

| Arquivo | Autoridade e ponto de entrada |
|---|---|
| InternalExternalStructureBlueprint.cs | Asset de autoria. Node contém Parts com ocupação e Placements de Props. Copy cria a instância com configurações próprias. ModelSet.cs fornece modelos compartilhados. |
| StructureComponent.cs | Generate constrói representações de cada Node, RefreshAnchors liga os portais, Install associa funções e ResolveDevices conclui referências. Representation.Build cria malha, painéis e caixas. RefreshProps sincroniza equipamentos sem refazer as Parts. |
| Moonpool.cs, MoonpoolComponent.cs, FaceOpening.cs | Problem valida um rascunho. Apply cria dois cortes com um mesmo dono e um par de anchors. Build cria a região de água em Play Mode. SetLevel recebe metros acima do piso. |
| SubmarineComponent.cs, StructuralHull.cs | Measure agrega massa seca e momento local. Configure associa o corpo exterior e o solver de Assets/Scripts/Physics/Liquid. StructuralHull soma carga e lastros em FixedUpdate. |
| MountRules.cs | Resolve recebe posição anterior, proposta e grade padrão em metros. Devolve posição local. SetPropTransform no Node propaga a mudança aos filhos. |
| Devices/DeviceSettings.cs, Devices/StructureDeviceComponent.cs | Configurações serializadas por referência na Placement. Create seleciona a configuração. Install cria o componente, Attach resolve Owner, Node, Prop e Body. |
| Devices/LogicalWiring.cs, Devices/DeviceBus.cs | Wire descreve uma aresta. LogicPorts lista e valida os terminais. SignalGraph resolve operações. DeviceBus adapta valores ao runtime. |
| Devices/PanelControl.cs, Devices/SignalIndicator.cs, Devices/CommandInput.cs | IInteractable para comandos físicos, barra visual e ponte de grupos. |
| Devices/PanelGroups.cs, Assets/Editor/ConstructionTarget.cs | Grupos físicos e seleção de funções por Prop. ResolveGroups usa o registro da estrutura. DeviceBus.Deliver aplica as propriedades compartilhadas com wiring. |
| Devices/CommandController.cs, Devices/CommandConsoleComponent.cs, Devices/ConsoleInstruments.cs | Roteamento por operador, sessão, teclas pessoais e instrumentos. Assets/Scripts/Player/PlayerInputReader.cs alterna os mapas. |
| Devices/PropulsionComponent.cs, Devices/BallastComponent.cs | Potência por fonte e líquido armazenado. |
| Devices/StructureCameraComponent.cs, Devices/StructureMonitorComponent.cs, Devices/StructureSonarComponent.cs | Feed sob demanda, Canvas físico e sensor. A projeção e a memória continuam em Assets/Scripts/Navigation/Sonar. |
| Assets/Scripts/Portals/PortalComponent.cs, SpatialEntity.cs, PortalRenderer.cs | Passagem, espaço da entidade, pose e projeção da câmera. Shader em Assets/Materials/Portals/Resources/DeepWatersPortal.shader. |
| Assets/Editor/ConstructionWindow.cs, ConstructionFaces.cs, ConstructionDevices.cs, ConstructionWiring.cs | Janela parcial, seleção e montagem, aberturas, catálogo e grupos, conexões e bancada. |
| Assets/Editor/ConstructionLogicTests.cs, StructureDeviceTests.cs, PassageTests.cs, ConstructionTests.cs | Suíte de edição com trechos de Play Mode. |

## Contratos

- RegisterDevice recebe uma função montada, rejeita identidade conflitante e atualiza DeviceVersion. GetDeviceById retorna o componente local ou null. GetDevices<T> permite filtrar por Node. OnDisable retira a função. A identidade lógica não depende do GameObject. Duas cópias do blueprint têm registros e estados independentes.
- Para alterar o grafo durante execução chame InvalidateWiring antes de editar Instance.wires. Ele retira contribuições e força resolução no próximo FixedUpdate. Não escreva no asset original. Configurações de catálogo continuam compartilhadas. O editor salva dados de autoria, sem referências a Transforms do preview.
- CommandController.Drive recebe grupo, estado, nível escalar, eixo e segundos desde a leitura. Cada link contínuo tem chave por operador. Dispose retira as respectivas contribuições, preservando eventos passados. A origem é responsável por autorização. O console verifica alcance e cabine, controla o cursor e restaura o mapa em Leave. Os bindings pessoais de teclado usam PlayerPrefs por ID de grupo.
- PropulsionComponent.SetPower recebe chave e fração entre −1 e 1. Zero retira só essa chave. O total é limitado por Min/Max Power. Acceleration Rate e Deceleration Rate são frações/s, padrão 2 e 3. Max Force padrão 120000 N. FixedUpdate aplica AddForceAtPosition ao corpo exterior. Torque resulta do braço entre ponto de aplicação e centro de massa.
- BallastSettings usa Capacity em m³ (1), Density em kg/m³ (1000), Fill Rate e Empty Rate em m³/s (0,1), Initial e Target em [0,1]. Center é local em metros. Massa em kg é Capacity × Fill × Density. Taxa zero impede movimento no sentido correspondente. Desativar a bomba ou quebrá-la preserva o conteúdo. O modelo admite admissão e descarte em qualquer posição, sem verificar pressão ou captação. O solver mantém o volume externo descontadas apenas as Moonpools válidas, limitado a zero.
- StructureCameraComponent.Aim recebe graus locais e limita o alvo. ResetAim retorna a Initial. Read solicita atualização e devolve a textura disponível, possivelmente null. Consumidores compartilham a captura. Sem pedidos por mais de dois frames, Release libera a textura. O filho de captura usa LiquidCamera no exterior. StructureSonarComponent.Read reutiliza o renderer e a memória do sonar, com intervalo mínimo de 0,05 s.

## Ordem e estabilidade

SignalGraph recebe dispositivos e conexões em ordem serializada. O construtor registra erros de ID, tipos, combinações ou ciclos. Qualquer ciclo de dispositivos habilitados é rejeitado conservadoramente. Os IDs de portas são valores de enum. Acrescente novos valores no fim. Uma saída pode alimentar vários destinos.

Step recebe segundos e um leitor de porta. Calcula todas as entradas antes da entrega, com um passo por salto. Pressed é um contador de bordas. State e Active são estados. Booleanos acionam eventos só na subida. Números exigem Threshold explícito para gerar booleanos. A transformação aplica zona morta, remapeamento linear, inversão, multiplicador, offset, limites e threshold. Set combina por Last (última conexão na lista), Sum, Average, Minimum, Maximum ou And, Or, Xor. Vetores têm Set/Last.

Em cada destino a base é o Set combinado ou o valor acumulado. Toggle usa paridade, Increment e Decrement aplicam um passo por evento e Rate soma valor × segundos. Um Set persistente volta a definir a base no passo seguinte. Pulse solicita ação instantânea. Permit e Active são entregues antes das ações. Door.Permit impede novas operações enquanto falso, sem fechar à força. Aberturas ainda verificam ocupação. Desconectar não reverte pulsos. A potência perde sua contribuição e Permit retorna a verdadeiro. A bancada executa a matemática sem os efeitos de gameplay.

## Adicionar capacidades

Exemplo mínimo de leitura de potência por um novo indicador usando o contrato existente, sem consultar a classe da fonte:

```csharp
var bar = node.AddProp(data.models, "device/Indicator", Side.Interior, position);
data.wires.Add(new Wire {
    source = motorId, output = Port.CurrentPower,
    target = bar.devices[0].id, input = Port.Value,
    operation = Operation.Set, multiplier = .5f
});
```

Para outra aparência use um prefab fixo e Add function to fixed prop. Para outra resposta visual altere SignalIndicator.Update ou acrescente um modo serializado a PanelSettings. Para uma capacidade inédita acrescente DeviceKind no fim, derive DeviceSettings com [Serializable], registre em Create e em ModelSet.Devices, derive StructureDeviceComponent e inclua a fábrica em Install. Use ResolveReferences para procurar outras funções já registradas e libere recursos em OnDisable chamando base. O Inspector do editor percorre os campos visíveis. Use LogicPorts.List e Type para entradas e saídas e DeviceBus.Read/Tick para os adaptadores. Adicione uma operação em Operation, LogicPorts.Problem e SignalGraph.Step. Inclua limite, validação em ValidateDraft e um caso isolado em ConstructionLogicTests.

Uma nova origem autorizada, inclusive um futuro controlador de mech, mantém seu próprio CommandController, chama Drive nos dois estados e Dispose na saída. Para criar um comando sem escrever código use um grupo e uma ou mais associações Signal com CommandInput. Um instrumento novo pode expor Read sob demanda, ser selecionado em CommandConsoleComponent e desenhado em ConsoleInstruments.Instrument. Teste encerramento, duas instâncias e ausência de consumidor.

## Autoria e fronteira de conteúdo personalizado

Em Assets/Editor/World, WorldEditorWindow mantém a seleção. WorldEditorWorkflow troca páginas, WorldEditorGuide abre Markdown e associa dependências. WorldEditorProps.NewPrefabDefinition cria uma referência ao prefab persistente. WorldEditorAssets.Register recebe mundo, definição e perfil opcional, valida a definição, cadastra na biblioteca e acrescenta uma regra direta se faltar. O destino ainda precisa ser atribuído ao bioma ou ao mundo. A seleção de um asset para edição não muda automaticamente os consumidores.

O fluxo de dados segue WorldProfile → WorldGenerator → WorldLoader → prévia ou WorldManager. [Mundo](World.md) documenta os contratos de terreno, pintura e geometria. A definição ambiental AssetDefinition seleciona o recurso. PropRule restringe onde ele aparece. ModelSet.PropType é a entrada do catálogo de construção. O prefab é o recurso comum aos dois caminhos. Exportar uma variante não transfere regras ambientais, grupos ou wiring.

ConstructionActions cria uma cópia do catálogo ao incluir um prefab. ConstructionCore valida o rascunho do editor e do RuntimeBuilder. Builder/BlueprintFile reconecta as definições pelo catálogo compatível. RuntimeBuilder.Deploy substitui atores após validar a implantação. A ponte usa CommandConsoleComponent para a sessão e CommandController para grupos. PanelControl pode emitir sinais sem sessão.

Preserve o conteúdo distribuído em Assets/Blueprints e salve perfis, catálogos e blueprints próprios em Assets/Custom. Mova assets no Project para preservar .meta. Mantenha IDs estáveis nas referências já publicadas. Um catálogo copiado conserva os IDs dos tipos anteriores. Verifique colisões de IDs antes de combinar listas. As definições adicionais funcionam com algoritmos já compilados. Novos contratos de equipamento, algoritmos e portas exigem C# e testes de compatibilidade. Os presets dependem do modelo Lagoon identificado por GUID. New profile permite começar com ruído sem esse modelo. Não há descoberta de pacotes externos, resolução global de conflitos entre mods ou importação dinâmica de prefabs pelo JSON.

## Auditoria de composição cooperativa

Diagnóstico antes da extração, por impacto e motivo de alteração.

| Impacto | Evidência | Consequência |
|---|---|---|
| Alto | SandboxSession.SpawnPlayer instanciava o prefab antes de atribuir SpatialEntity.space. PlayerInputReader.OnEnable habilitava o mesmo teclado em toda cópia. PlayerLook.Start altera o cursor. | Um segundo ator podia ler comandos, mostrar câmera, áudio e HUD ou iniciar na referência espacial errada. |
| Alto | StructureComponent copia o blueprint e registra dispositivos localmente, mas duas cópias tinham os mesmos IDs lógicos. | Um ID de função sozinho não identifica o alvo fora da estrutura. |
| Alto | RuntimeBuilder pausa Time.timeScale e troca controles. SandboxSession.Deploy substitui atores. Listas estáticas Active de SpatialEntity, PortalComponent, LiquidRegion e LiquidRenderer atravessam ciclos de sessão. | Uma sessão por processo ainda é pressuposta em operações de teste. Antes de vários mundos simultâneos, particionar registros por cena física e trocar pausa global por bloqueio local. |
| Médio | WorldManager.OnEnable consultava SandboxSession e SandboxSession exigia WorldManager. RuntimeBuilder exige SandboxSession que também instala o builder. | A geração conhecia um consumidor específico. O builder continua ferramenta de cenário. Para outro modo, extrair o contrato de implantação só quando houver segundo consumidor. |
| Médio | CommandConsoleComponent já guarda Operator e revalida alcance e espaço. Sua interface, cursor e bindings usam dispositivos locais. PanelControl consulta a tecla do operador para ações mantidas. StructureMonitorComponent usa Camera.main para decidir visibilidade. | Preservar execução por grupos. Antes de cooperação real, separar posse autorizada, comandos mantidos e observadores por câmera. |
| Médio | BlueprintFile usa chaves de equipamentos do modelo, catálogos e líquidos compatíveis. Componentes convencionais usam variantes persistentes. | Referências arbitrárias de cena não são portáveis. Falta validar todos os Inspectors, eventos e referências entre objetos compostos. |
| Baixo | Editor em Assets/Editor, diagnósticos de MovementComponent, JumpComponent, LiquidInteractionComponent e SonarComponent protegidos por diretivas de compilação. | Manter separação, sem migração ampla de assemblies. |

## Composição e identidade

O Sandbox é uma cena, sem classe central. O objeto Lagoon Sandbox reúne componentes que também podem ser configurados em outras cenas. [Guia de montagem](Sandbox.md#montar-um-cenário-por-componentes).

```text
WorldRun → WorldManager → WorldGenerator + WorldLoader
  Preparing → StructureSpawnPoint → StructureComponent → registro por instância
  Loaded    → PlayerSpawnPoint → PlayerFactory → jogador + espaço inicial
  Stopping  → cada assinante encerra o que criou
RuntimeBuilder → pontos selecionados → implantação com reversão em caso de falha
```

- **Enviroment/World/WorldRun.cs** cria uma cópia do perfil, aplica parâmetros de teste e solicita geração. Mantém o envelope navegável e emite eventos síncronos. WorldManager voltou a depender apenas de Generate On Enable e do perfil. Deixe a geração automática desligada se World Run dirigir o teste. Outros modos podem usar diretamente WorldManager.Generate e Clear.
- **Construction/StructureSpawnPoint.cs** cria uma raiz e um interior isolado. Valida o casco exterior, conserva a autoridade física desse corpo e distingue estruturas estáticas. Na limpeza libera consoles e desativa a raiz antes de destruí-la. Interior Offset deve separar os volumes inteiros. A validação de igualdade de origem não detecta toda interseção possível.
- **Player/PlayerSpawnPoint.cs** escolhe spawn no mapa ou na cabine, verifica limites e obstrução. Depende de WorldRun para a resolução do terreno. O campo Cabin Source é uma referência específica ao ponto de estrutura, sem busca pelo primeiro submarino da cena. A referência Actor identifica a instância ativa. Pontos sob o mesmo WorldRun recusam IDs repetidos e dois operadores do teclado.
- **Player/PlayerFactory.cs** não depende de mundo ou ponto de spawn. Instancia sob um pai inativo, atribui identidade, papel e espaço antes de ativar. Depois sincroniza os contatos líquidos. Despawn desativa imediatamente e solicita destruição ao fim do frame. A fábrica recebe coordenadas mundiais. O chamador direto deve validar colocação, unicidade de IDs e reservar o controle local.
- **Construction/Builder/RuntimeBuilder.cs** possui a operação Deploy. Valida o rascunho, prepara outra estrutura e outro ator. Se a preparação falhar, remove os candidatos. O mundo permanece carregado. A ferramenta recusa abrir ou implantar com outro ponto de jogador ocupado no mesmo WorldRun. A pausa ainda é global e não deve ser usada em partida compartilhada.

### Criar um ator fora da cena de testes

Em Play, com um campo PlayerInputReader apontando ao prefab Sandbox Diver e posição livre, o chamador pode manter a referência retornada enquanto o ator existir.

```csharp
var actor = PlayerFactory.Spawn(prefab, position, Quaternion.identity,
    PlayerControl.External, "diver-2");
var motor = actor.GetComponent<PlayerMovement>();
// Enviar antes de PlayerMovement.Update a cada frame com intenção de movimento.
motor.SubmitMovement(Vector3.forward);
// Ao encerrar a participação do ator
PlayerFactory.Despawn(actor);
```

Separe as chamadas entre criação, atualização e encerramento. Para nascer em cabine forneça o argumento space com o Transform retornado por InteriorNode e converta a posição dos pés para coordenadas mundiais. **Local** usa PlayerInputReader, PlayerLook, adaptadores de item, interação e grab. **External** mantém simulação, colisões e inventário individual, desativa dispositivos de apresentação locais e não habilita o mapa do teclado. Para componentes adicionais de interface, adicione PlayerIdentity ao prefab e inclua os Behaviours do próprio prefab em Local Only. O sonar portátil consulta o papel do portador ao equipar. Scripts de terceiros ainda devem evitar efeitos locais em Awake.

### Comandos e equipamento

PlayerMovement.SubmitMovement recebe eixos locais finitos e sprint opcional. Recusa operador local, limita magnitude a 1 e consome o último pedido na próxima atualização. A ausência de novo pedido devolve intenção zero. O motor de movimento e a interação líquida continuam responsáveis pelas velocidades efetivas. O caminho local lê o Input System e usa a mesma execução. Interação pontual externa pode chamar InteractionComponent.TryInteract no ator correto. Ela revalida origem, alcance, obstrução, máscara e CanInteract e transmite o GameObject a Interact. Consulte PlayerIdentity.Id nesse objeto. O console reserva a interface para um operador local, mantém Operator e libera contribuições com Leave. Para outras fontes autorizadas de grupos use CommandController por operador e finalize com Dispose.

O GUID do asset referencia conteúdo. O ID do blueprint identifica a definição lógica. StructureComponent.InstanceId identifica uma instância durante sua vida e permanece ao chamar Generate na mesma raiz. Para enviar um comando futuramente, resolva primeiro a instância selecionada e depois GetDeviceById com o ID local da função. Duas cópias têm IDs de função iguais, mapas de dispositivos e configurações mutáveis diferentes. O estado vivo fica na cópia Instance e nos componentes. O modelo original e as variantes permanecem recursos compartilhados. PlayerIdentity.Id pode ser fornecido pelo chamador ou gerado para aquela criação. Nenhuma dessas chaves concede autoridade.

### Limites e evolução

- Um futuro modo cooperativo precisará vincular conexões aos atores, conferir autorização, alcance e espaço na autoridade e manter um mapa de entidades por sessão. InstanceId ainda não é restaurado após recriar uma raiz. Não existem transporte, replicação ou reconciliação.
- Antes de sincronizar, separar snapshots de pose e velocidade exterior, espaço e pose relativa dos ocupantes, estado de portas, alvos de motores, lastros, comandos mantidos e posse de console. Não transmitir referências Unity, texturas de monitor ou objetos de preview.
- Para acrescentar um sistema de teste, assine a fase apropriada em OnEnable, libere recursos em Stopping e remova assinaturas em OnDisable. Para novo equipamento, use o registro local e o contrato descritos acima. Para nova fonte de comando, mantenha a leitura fora do motor e valide o autor antes da execução.
- O GUID de SandboxSession.cs acompanha WorldRun.cs. A cena Sandbox distribuída recebeu os pontos e as referências separadas. Em cópias externas antigas migre valores de jogador, veículo e builder para os novos componentes antes de salvar. Não há migração automática de cenas de terceiros.

### Configuração por instalação

- ModelSet.PropType.functions contém padrões serializados. PropConfiguration.Capture copia a configuração portátil. Node.AddProp e ConstructionCore.Duplicate usam PropConfiguration.Copy para clonar os tipos concretos, renovar IDs de dispositivos e grupos e remapear destinos locais. Defaults procura a função pelo tipo único permitido na prop. Os valores são cópias completas, sem herança dinâmica do catálogo.
- Em Assets/Editor, PropCatalogAuthoring cria cópias do catálogo. ConstructionDevices usa FunctionForm e SerializedProperty para gravar na Placement do rascunho. ConstructionComponents edita um PrefabWorkspace descartável. Save variant grava outro prefab e EquipmentPrefab guarda referência e chave. Os componentes nativos já chegam configurados à instanciação. Não dependa do registro estrutural em Awake do modelo. Para funções registradas use ResolveReferences depois de Install.
- StructureSonarComponent resolve caminhos relativos ao modelo no Sensor.Data da instância. Origem, referência e alvo usam nomes relativos e dependem da hierarquia. Wiring e monitores usam IDs lógicos no registro da estrutura. Um novo MonoBehaviour comum precisa de campos serializáveis e assembly de runtime. Para uma nova função com identidade e portas, atualize também a fábrica DeviceSettings.Create, instalação, portas, cópia de vínculos e testes de duplicação.
