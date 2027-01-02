# Oficina de veículos

## Construir sem arrastar entre janelas

1. No Project escolha **Create → Construction → Internal External Structure Blueprint**. Em **Tools → Deep Waters → Construction**, use os seletores circulares de Blueprint e Model Set. Para o exercício use Nereida Models com o tamanho de célula do Nereida.
2. Selecione um Node pelo índice. **+** adiciona um Node. Em **Build**, escolha a Part Cabin e clique na Scene View. Coloque duas células vizinhas no mesmo andar. Use o botão central para mover a vista, Shift e botão central para orbitar. Em **Edit** selecione a peça. [Construção](Construction.md) explica **Faces & openings**, cortes retangulares e Apply. Reserve os pisos dos poços.
3. Em cada célula inferior use **Add moonpool**, Water e **Apply moonpool**. Para copiar escolha **Edit moonpool → Duplicate moonpool**, ajuste Floor, First tile X / Z e Tiles X / Z e confirme. A cópia precisa de células livres. O nome na árvore leva ao portal. Faça alterações sobre o rascunho e use **Cancel moonpool preview** para descartá-las. Veja [Passagens](Passages.md).
4. Em **Build → Devices**, instale um Thruster e uma Camera no exterior. Instale um Ballast, dois indicadores e um CommandConsole no interior. Use **Label** para diferenciar tudo. W, E e R manipulam a seleção. With wires inclui as conexões ao duplicar. F enquadra. A seta ciano do propulsor mostra a força positiva. A amarela mostra a reversa.
5. Em **Edit → Mount**, Custom Grid seleciona o incremento local em metros de cada eixo. Zero desliga esse eixo. Angle Step em graus substitui Snap de rotação quando positivo. Clamp usa Minimum e Maximum. Primeiro arredonda, depois limita, inclusive se a borda não pertence à grade. Lock preserva a coordenada original. Use **Clear constraints** para voltar ao padrão.
6. Ajuste Mounting Point em metros locais antes da escala e Offset em metros ao longo da normal. **Pick surface in scene** e um clique selecionam um collider da representação. Align To Surface orienta +Y para a normal. Lock To Surface testa o plano escolhido ao mover. O suporte deve continuar atingível. Para um painel móvel use **Mount on** com o ID da Prop. A translação e rotação do suporte movem os descendentes. **Detach** ou excluir o suporte conserva a pose dos filhos. Essas regras são de edição.
7. Instale CameraMonitor, Sonar externo e SonarMonitor. Escolha **Source** em cada monitor. Para articular uma câmera desmarque Lock X e Lock Y. **Test articulation** altera só o frustum de preview. Os padrões são todos bloqueados, limites X ±80°, Y ±150°, Z ±45°, velocidade 60°/s. A rotação é local à montagem. O feed usa 512 × 288 a 15 Hz por padrão.
8. Acrescente Button, AnalogLever, BinaryLever e Indicator. E aciona o alvo. Segure E para mover a alavanca, solte e pressione novamente para inverter. Spring retorna ao Neutral. Para controle incremental use Minimum −1, Maximum 1, Neutral 0 e operação Rate. Em Button, Pressed conta acionamentos e State mostra o estado mantido. Para indicar um booleano, configure Initial do Indicator em 1 e conecte Active. Para uma barra, conecte Value e ajuste o intervalo.
9. Em **Wiring → + Connection**, escolha From, Output, To, Input, Operation e Combine. **Confirm connection** exige compatibilidade. Na seleção de uma função, Use as source e Use as target também preenchem o rascunho. Clique numa linha para editar, desmarcar Enabled ou usar **Delete connection**. No modo Both, linhas no Node ativo ligam Props dos dois lados. A ponta indica o destino. Cinza indica desligada e amarelo indica seleção. A lista alcança também outros Nodes. Find device busca tipo, lado, nome ou N seguido do índice.
10. Experimente a tabela abaixo. Em **Reset signal preview**, altere os valores e use **Step 0.1 s**. Cada passo calcula uma etapa sem física, captura ou ping. Para 0,75 com multiplicador 0,5 espere 0,375. Reinicie após alterar o circuito.
11. No console use **+ Control group** e **+ Device**. Label nomeia um comando livre. Structure action usa uma ação existente do mapa Structure, o campo vazio deixa o controle no painel, Custom input recebe um caminho do Input System como `<Keyboard>/f` ou `<Gamepad>/rightStick`. Held, Press, Released, Toggle, Axis e Vector determinam leitura. Use Power com Held, Toggle ou Axis, Rotate com Vector. Para dirigir uma porta instale CommandInput, ligue o grupo com Signal e use as saídas em Wiring. **Estimate thrust** soma forças e torques locais por Node no centro de massa seco, sem carga, rampas ou arrasto. **Duplicate group** cria cópia editável.
12. Use **Wiring → Validate blueprint**. Verifique IDs, fontes e destinos antes de **Apply → Save Blueprint**. Revert recarrega o asset. Para instanciar, adicione StructureComponent e SubmarineComponent com origens distintas, Enable Physics e Anchored desativado para movimento livre. Siga os detalhes do jogador em [Navegação](Navigation.md).

| Origem | Destino | Operação | Resultado |
|---|---|---|---|
| Button.Pressed | Thruster.Active | Toggle | Um acionamento por pressão |
| AnalogLever.Value | Thruster.TargetPower | Set | Potência absoluta |
| AnalogLever.Value | Ballast.TargetFill | Rate | Fração por segundo |
| BinaryLever.Value | Ballast.TargetFill | Set | 0 ou 1 |
| Ballast.CurrentFill | Indicator.Value | Set | Preenchimento |
| Button.Pressed | Sonar.Ping | Pulse | Solicita um ping |
| BinaryLever.State | Door.Permit | Set, And | Autorização para novos comandos |
| CommandInput.RotateInput | Camera.RotateInput | Set | Velocidade angular pelo controle |

## Pilotar WiringTest (exemplo histórico)

O blueprint WiringDemo não está incluído nesta árvore. Para pilotar agora use [Sandbox](Sandbox.md).

Suba pela abertura inicial com Espaço. Saia para a plataforma e aproxime-se do painel. Engines alterna os dois motores longitudinais, inicialmente ativos. Cruise mantém potência mesmo ao sair da sessão. Trim muda a meta de bombordo e Dive seleciona o tanque de estibordo. Para pilotar, mire o corpo cinza livre do console e use E. [Navegação](Navigation.md) lista as teclas. Em Keyboard bindings clique no comando e pressione uma tecla livre. Default remove a preferência local. Escape sai da sessão.

Use View ao lado de uma câmera ou do sonar e Close para voltar. As barras da câmera ajustam yaw e pitch. No sonar use 2D, 3D, Relative, Center e os controles de rotação e distância. O modo espacial usa as coordenadas da memória do sensor. O modo compacto usa radar ortográfico. Trocar de modo não emite ping. O monitor físico compartilha o feed selecionado. Speed inclui a componente vertical, Vertical indica apenas Y, em m/s. HDG, Pitch e Roll são graus. A profundidade em metros depende da superfície exterior conhecida.

## Abrir a mesma porta de dentro e de fora

Em **Build → Devices → Exterior**, ative **Snap device to panel**, escolha **Button** e clique na parede do casco ao lado do recorte. Nomeie o botão em Label, por exemplo Acesso externo. Em **Wiring → + Connection** escolha o botão como From, Pressed como Output, a Door interna como To, Open como Input e Toggle como Operation. Confirme e salve. O botão de dentro pode manter sua conexão Pressed → Open com Toggle. Ambos acionam a mesma porta. Use E mirando o botão e saia da área da passagem antes de fechar.

Um dispositivo fixo pertence a um lado por vez. Em View Both, o seletor de Devices escolhe onde a próxima função será instalada. Para usar uma Prop externa existente escolha **Edit → Function → Button → Add function to fixed prop**. A frente dos controles procedurais é −Z local. Ao instalar um controle diretamente sobre um painel a ferramenta orienta essa frente para fora da superfície. A ligação lógica usa o registro da estrutura nos dois espaços.

Para acelerar basta **AnalogLever.Value → Thruster.TargetPower**, operação **Set**, motor Active e corpo exterior livre. Segure E na alavanca para aumentar a potência, solte para mantê-la e segure novamente para inverter o movimento da alavanca. Se houver um botão Pressed → Active em Toggle, pressione-o somente para inverter a disponibilidade do motor.

## Grupos diretos sem console

1. Em **Edit** selecione Button, BinaryLever ou AnalogLever. Abra **+ Control group → + Device**. Clique na Prop ciano na Scene ou na lista por Node. **Preview node** troca o Node visível. Escolha **Function** quando houver mais de uma função. Amarelo indica seleção. **Esc** cancela.
2. Escolha **Property**, ajuste os valores e clique em **Confirm device**. Repita para cada propriedade, inclusive do mesmo componente. **Pick target** troca o destino. **Locate** mostra a Prop. Em Wiring, **Pick source** e **Pick target** usam o mesmo seletor.
3. Para marcha e ré selecione TargetPower e use OFF −1 e ON 1 na binária. Para aceleração gradual use Minimum 0 e Maximum 1 na analógica. Set interpola pelo curso. Rate integra por segundo fora do neutro. Cada vínculo de potência soma uma contribuição independente limitada pelo propulsor.
4. No botão escolha Enabled e Toggle para ligar ou desligar os motores mantendo a potência solicitada. Set grava o valor por acionamento. Ações como Ping usam Pulse. O modo físico do botão continua controlando suas saídas de wiring.
5. Use **Apply** e **Save Blueprint**. A aceleração depende dos propulsores, da distribuição de massa e dos líquidos.

## Pilotagem por wiring


Em **Edit**, selecione a Prop e abra as configurações do dispositivo acima de Mount. Ajuste Max Force em N, Field Of View em graus ou Detection → Range em metros. Salve o blueprint.

No botão ou alavanca interna escolha **Wire from here**. Em Wiring, **Show interior + exterior** exibe os dois espaços. Escolha o destino em **To** ou selecione a outra Prop em Edit e use **Wire to here**. Confira os lados, escolha as portas e use **Confirm connection**. Para iniciar outra ligação, confirme ou cancele a atual.

- Para marcha e ré, ligue AnalogLever.Value a Thruster.TargetPower com Set e intervalo da alavanca de −1 a 1.
- Para subir e descer, use um propulsor apontado para cima e dois botões Momentary. Ligue Button.Value a TargetPower com Set e Sum em ambos, usando multiplicadores +1 e −1. Value vale 1 durante a pressão e volta a 0 após a soltura e o cooldown. A força depende da massa e da flutuação.
- Para virar, use dois propulsores paralelos afastados do centro. Some contribuições opostas dos botões de direção à marcha usando Sum em todas as ligações de potência.
- Ligue Button.Pressed a Sonar.Ping com Pulse. Em cada monitor interno escolha o sonar ou câmera exterior em Source.
