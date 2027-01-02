# Dispositivos estruturais e pilotagem

Veja também [a oficina de wiring, lastros e câmeras articuladas](Wiring.md) para a cena WiringTest.

## Teste rápido

Abra **Assets/Scenes/NavigationTest.unity** e entre em Play. O jogador começa sob a abertura. Segure Espaço para subir pelo centro, mova-se para a esquerda ao emergir e solte na plataforma. Olhe para o bloco cinza abaixo dos três monitores e pressione **E**. Se mirar num monitor, E atua diretamente nele.

| Controle padrão | Função no console |
|---|---|
| W / S | Avançar / recuar |
| A / D | Deslocar lateralmente |
| Espaço / Ctrl esquerdo | Subir / descer |
| Q / E | Girar para bombordo / estibordo |
| Setas acima / abaixo | Elevar / baixar a proa |
| Z / C | Inclinar para os lados |
| Segurar botão direito e mover o mouse | Olhar para os monitores |
| Mouse livre | Potência, grupos, seleção de câmeras e ping |
| Escape ou Leave | Devolver controle ao jogador |

Use os pilares para comparar a imagem da proa com a da popa. O painel tem rolagem. Os grupos Held funcionam enquanto pressionados. O controle Power ajusta a fração solicitada. Ao soltar, o propulsor perde potência gradualmente e o casco conserva inércia. A leitura de profundidade usa a região de líquido do corpo exterior e sua superfície local. Um traço indica ausência de referência livre conhecida.

![Dois monitores de câmera e o sonar central instalados no interior de NavigationTest](NavigationMonitors.png)

Captura da câmera do jogador durante o teste de navegação. O painel de comandos sobreposto não faz parte da textura da câmera.

## Montagem sem arrastar objetos

1. No Project, use **Create → Construction → Internal External Structure Blueprint**. Abra **Tools → Deep Waters → Construction** e selecione o asset e um Model Set pelo seletor circular. Para experimentar uma montagem pronta use **Save copy** com **Nereida** e preserve seu Model Set.
2. Construa o casco com Parts procedurais. Crie uma moonpool numa célula inferior com **Edit → Add moonpool**, escolha Water e confirme. Consulte [Passagens](Passages.md). Para flutuação neutra aproximada em água de 1.000 kg/m³, ajuste a massa total em kg para 1.000 vezes o volume efetivamente deslocado em m³. A demonstração usa 74.000 kg e 80 m³ menos 6 m³ da piscina, antes da carga.
3. Em **Build → Devices**, clique no tipo e na Scene View. Escolha Interior ou Exterior acima da lista de dispositivos. Thruster, Camera e Sonar usam sempre a representação exterior. **Snap device to panel** usa o primeiro painel atingido. Desmarque para usar o plano do andar. Selecione o Prop na árvore e ajuste posição, rotação e escala em **Edit** com W/E/R ou campos numéricos. Use F para enquadrar. Dê nomes distintos em Label. Props fixos de lado único também aceitam **Add function to fixed prop**. Para um modelo próprio use o prefab do Prop. Carga solta e Props em Both não recebem funções.
4. Instale **Thruster** no exterior. A seta indica a força positiva. A direção local normalizada e o ponto de aplicação em metros seguem o Transform do Prop. Use escala unitária para manter o deslocamento em metros. Max Force é dado em newtons. Min/Max Power limitam a fração e as taxas indicam variação de potência por segundo. Instale uma dupla à esquerda e direita, com direção +Z. Para reproduzir o exemplo, use X ±1,8, Y −0,5 e Z −3,01. Adicione um lateral em X −2,82 com força +X e quatro verticais em Y 2,32 com força +Y, dois em Z ±1,75 e dois em X ±1,75.
5. Coloque **Camera** fora do casco com +Z apontando para a cena. Para a popa gire Y em 180°. As imagens têm 512 × 288 a até 15 Hz por padrão. Instale **CameraMonitor** no interior. A frente é −Z. Escolha **Source** no Inspector do dispositivo. Cada monitor seleciona sua fonte. E troca para a próxima câmera. Os monitores usam Canvas World Space na camada UI, excluída das capturas.
6. Coloque **Sonar** no exterior. Ajuste Detection, Classifier e Display. A origem e a direção usam o Transform do dispositivo e o deslocamento local. Evite referências a Transforms temporários do editor. O mapa usa a raiz exterior como centro e referência de orientação. **Expanded** seleciona a vista espacial. Instale **SonarMonitor** dentro e associe a fonte. E solicita um ping. A atualização da imagem não emite raios. Desative Clear Memory On Ping para conservar ecos anteriores durante o tempo configurado.
7. Para alavancas e botões use [grupos diretos](Wiring.md#grupos-diretos-sem-console). O **CommandConsole** é opcional para instrumentos e comandos. Em **+ Control group** o campo **Structure action** aceita o nome de uma ação do mapa Structure. Deixe-o vazio para controle pelo painel ou preencha Custom input. A antiga lista fixa de direções é convertida em nomes de ações ao carregar o blueprint.
8. Opcionalmente, use **Door** em um corte interno. Centralize e ajuste a escala do bloco unitário de 1 × 2 × 0,1 m à abertura. Se houver portal, escolha o anchor interior correspondente. O painel retrai instantaneamente, deixando o botão lateral. A porta recusa fechamento quando detecta um CharacterController ou corpo móvel na área consultada. O modelo inicial usa caixa e malha no mesmo filho. Não associe duas portas ao mesmo par.
9. Confirme com **Apply** e **Save Blueprint**. Duplicar uma instalação gera novos IDs e mantém os destinos dos grupos copiados. A remoção de um dispositivo pela janela limpa vínculos de grupo e wiring. Confira fontes de monitores em Validate blueprint.
10. Para instanciar, crie um GameObject, adicione **StructureComponent** e selecione Blueprint. Escolha origens de escala unitária em locais separados. Adicione **SubmarineComponent**, ligue Enable Physics e desmarque Anchored. Ponha o exterior na água e mantenha o interior fora do oceano. Use um jogador com PlayerInputReader, PlayerInteractionController, InteractionComponent apontando pela câmera e SpatialEntity. A cena de teste já contém esse conjunto. No console, Keyboard bindings armazena preferências pessoais sem modificar o mapa Structure ou o blueprint.

### Grupos de exemplo

| Grupo | Modo | Associação |
|---|---|---|
| Forward / Backward | Held | Port e Starboard +0,75 / −0,75 |
| YawRight | Held | Port +0,55 e Starboard −0,55 |
| YawLeft | Held | Valores inversos |
| Up / Down | Held | Quatro verticais +0,35 / −0,35 |
| PitchUp | Held | Proa +0,7 e popa −0,7 |
| RollRight | Held | Esquerda +0,7 e direita −0,7 |
| Ping | Press | Sonar → Ping |
| Troca de imagem | Press | CameraMonitor → NextCamera, PreviousCamera ou SelectCamera |
| Porta | Press | Door → Open, Close ou Toggle |

## Implementação e limites

Cada Placement guarda uma lista de configurações serializadas por referência. O blueprint é clonado. O registro de StructureComponent pertence à cópia e resolve os vínculos após criar todos os Nodes. GetDevices<T>(node) filtra por classe ou capacidade. A massa opcional de cada função fixa soma-se uma vez ao momento e à massa seca. Não aumenta o volume. Carga solta continua no StructuralHull.

ControllerGroup combina associações independentes. Cada operador mantém uma chave de contribuição por link. O propulsor soma e limita o resultado antes de aplicar AddForceAtPosition em FixedUpdate. Para testar fora de uma estrutura, adicione PropulsionComponent a um corpo físico ou filho e use SetPower(origem, valor). Envie zero com a mesma chave ao soltar. Não existe correção automática de atitude ou de deriva.

A sessão troca o mapa de ações local e mantém gravidade, colisões e líquidos. O operador sai por comando, distância, mudança de espaço ou indisponibilidade. Os equipamentos ativados explicitamente conservam seu estado. As câmeras usam LiquidCamera própria. Uma textura é compartilhada por fonte, com atualização sob demanda dos monitores próximos no campo da câmera principal. O teste de visibilidade não calcula oclusão por paredes. O sonar usa o mesmo sensor e renderer do equipamento portátil, com memória por instância. O filtro próprio cobre o casco do Node emissor. Em estruturas com vários Nodes os outros corpos podem aparecer no sonar.

Os modelos são provisórios. Cada Prop deve ter uma única interação direta inequívoca, pois a seleção física usa o primeiro IInteractable na hierarquia. Instale console, porta e monitores em Props distintos. A representação da embarcação no sonar é o marcador de orientação. As câmeras não renderizam a camada UI ou alimentam portais recursivos. A profundidade não estima pressão. Não há piloto automático ou compensação de carga.
