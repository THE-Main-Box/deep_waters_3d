# Movement Lab e conservação de momentum

## Quais objetos funcionam?

O Movement Lab aceita qualquer entidade que use `MovementComponent` com `CharacterController`. Pode ser um NPC, um veículo ou outro objeto controlado por scripts. `PlayerMovement`, câmera e Input System são dispensáveis. `JumpComponent` é opcional. Se estiver ausente ou desativado, a prévia ignora pedidos de salto.

Selecione a entidade ou um filho e clique em **Usar seleção**. Também é possível arrastar o componente até a barra da janela. Em Edit Mode o cenário envia comandos sintéticos, sem executar o piloto ou a IA. Ele testa deslocamento XZ e salto sobre piso plano. Em Play Mode, marque **Monitorar a entidade em tempo real (4 Hz)** se quiser consultar os dados. Por padrão a janela pausa o monitor e a simulação durante o jogo. A taxa do painel não limita a taxa de movimento.

Um Rigidbody, NavMeshAgent, Animator ou script que altera o Transform sozinho não fornece os dados desse pipeline. Não adicione MovementComponent a um objeto já controlado por outro motor só para observá-lo. Dois sistemas escrevendo a posição podem entrar em conflito.

## Ajuste rápido

Para **mudar só a direção**, ligue **Keep Momentum To Direction Change** e deixe **Enable Turn Speed Loss** desligado. O personagem pode ganhar velocidade desde o primeiro passo da curva. O tempo do giro não é um tempo de espera para acelerar. Isso também vale em uma inversão de 180°.

O Inspector e o Movement Lab mostram a explicação de cada parâmetro logo abaixo do campo. **Mostrar explicações** alterna entre a vista guiada e a compacta. **Abrir guia** abre o Markdown correspondente. As opções de giro aparecem ao ligar a mudança de direção. Os campos de retenção só aparecem se a perda opcional estiver ativa.

| O que você quer ajustar | Onde mexer | Como experimentar |
|---|---|---|
| Demora para ganhar velocidade | Max Acceleration (m/s²) | Aumente. Com Max Speed 10 e Max Acceleration 50, são cerca de 0,2 s do repouso até o alvo sem resistência. |
| Velocidade final baixa | Max Speed (m/s), Speed Multiplier e Drag | Confira X e Z. Drag positivo reduz a velocidade mesmo com o comando mantido. |
| Demora para começar a virar | Direction Change Acceleration (°/s²) | Aumente para encurtar a rampa. Zero remove a rampa. |
| A curva é larga | Direction Change Speed (°/s) | Aumente de 360 para 720. Se o giro for curto, ajuste também as rampas. |
| Demora para terminar a curva | Direction Change Deceleration (°/s²) | Aumente para frear mais tarde ou use zero para parar o giro ao alinhar. |
| Demora para parar ao soltar | Deceleration (m/s²) | Aumente a frenagem em X e Z. Mantenha Y em zero para não frear a queda. |
| No ar, acelera pouco | Air Control em PlayerMovement | É o fator linear. Em Cenário, o controle equivalente só afeta a simulação. |
| No ar, vira pouco | Air Direction Change Multiplier | Use 1 para girar como em solo. |
| Quer perder velocidade em uma inversão | Enable Turn Speed Loss e Reverse Momentum Retention | Ligue a perda e reduza a retenção. Deixe Momentum Retention em 1 para preservar curvas normais. |

**Teste de arrancada.** Em Cenário, use 60 Hz, giro de 90° em 0,1 s e sem salto. Com Max Speed 5, Max Acceleration 12, multiplicadores unitários e Drag zero, a velocidade chega a 1,2 m/s em 0,1 s e continua aumentando até 5 m/s por volta de 0,42 s, mesmo se o giro for lento. Compare com 0° no mesmo cenário. A linha cinza de comparação representa o controle clássico fazendo a mesma curva e pode perder velocidade ao frear um eixo e acelerar o outro.

## Primeira comparação

1. Selecione o objeto que contém `MovementComponent` ou um filho dele. Abra **Tools → Deepwaters → Movement Lab**. Para trocar de alvo, arraste o componente para a barra ou use **Usar seleção**. A janela mantém a referência enquanto outras seleções são feitas.
2. Em **Movimento → Mudança de direção**, marque **Keep Momentum To Direction Change**. O valor inicial é desligado. A edição altera os campos serializados do componente, com suporte a Undo, Redo e overrides de prefab. Salve a cena ou o prefab se quiser conservar a edição. Para testar sem editar um objeto original, use uma cópia.
3. Em **Cenário**, escolha 60 Hz, giro de 90° em 1 s e solte em 3 s. Desmarque o pedido de salto para isolar a curva. Ative **Comparar com controle clássico**. A linha cinza repete os mesmos comandos com a conservação desligada. As curvas se sobrepõem quando a opção no componente está desligada.
4. Use **Reproduzir**, **Pausar**, **Início** ou arraste **Tempo**. O controle de 0,1× a 2× muda apenas a reprodução. O marcador âmbar indica a amostra mais próxima. Na vista superior X cresce para a direita e Z para cima. A seta verde representa o alvo efetivo e a âmbar a parcela voluntária. O comprimento é relativo ao maior dos dois vetores no instante selecionado. Os gráficos inferiores mostram altura em metros e módulo da velocidade XZ em m/s ao longo do tempo em segundos.
5. Troque o giro para 180° e observe a velocidade. Para comparar as retenções, ative Enable Turn Speed Loss. Em **Salto**, altere o modo, sustentação ou corte. Em **Cenário**, programe um salto antes da curva para observar a autoridade aérea. As configurações de salto são detalhadas em [JumpComponent](JumpComponent.md).
6. Ao editar, a janela mantém o último gráfico até uma pausa de 120 ms nos ajustes. Undo/Redo e **Recalcular** solicitam atualização no próximo ciclo do editor. Use **Recalcular** após mudanças externas, inclusive na gravidade. Em Play Mode, habilite o monitor para editar e acompanhar a entidade real. A edição de componentes nesse modo é temporária. O cenário sintético fica suspenso.

## Cenário da prévia

Os controles da aba Cenário pertencem à janela. Não são gravados no componente. A janela reutiliza uma cena de prévia isolada, reinicializa o estado a cada execução e libera a cena ao trocar de alvo, entrar em Play Mode ou fechar a ferramenta. Os gráficos reutilizam os pontos projetados até mudar a simulação ou o tamanho disponível. Com momentum desligado, a curva clássica seria idêntica e sua segunda simulação é dispensada. Copia somente os campos serializados de movimento e do salto habilitado. Não clona scripts de jogador, câmera, entrada, renderização ou outras entidades. A cópia começa em repouso na origem, em apoio. A componente de movimento da prévia é ativa mesmo que o componente de origem esteja desabilitado.

| Controle | Padrão | Efeito na prévia |
|---|---|---|
| Frequência | 60 Hz | Passos de 1/30, 1/60 ou 1/120 s. |
| Duração | 4 s | Entre 1 e 10 s. A última amostra completa o passo em andamento. |
| Virar em | 1 s | Começa em +Z com alvo igual a MaxSpeed e troca a direção no primeiro passo a partir desse instante. |
| Giro desde +Z | +90° | De −180° a +180°. +90° aponta para +X. Uma inversão exata usa o desempate descrito abaixo. |
| Soltar direção | 3 s | Envia alvo zero. Se ocorrer antes da virada, prevalece a parada. |
| Controle aéreo linear | 0,3 | De 0 a 1. Ao selecionar um PlayerMovement, lê seu airControl como ponto de partida. Não altera o script do jogador. |
| Solicitar salto / Saltar em | ligado / 1,6 s | Pedido no passo mais próximo. Requer JumpComponent habilitado. |
| Manter por | 0,3 s | Tempo da pressão de cada salto. Zero simula um toque. |
| Segundo pedido | desligado / 2 s | Novo pedido sujeito a vagas, cooldown e buffer. Pedidos no mesmo passo contam uma vez. |
| Pedir queda rápida | desligado | Solicita durante a descida após soltar, respeitando EnableFastFall. |

O simulador chama a mesma integração de movimento, gravidade, Drag e os mesmos eventos de salto usados em jogo. O único contato sintético é o piso horizontal em Y = 0. A posição prevista é a soma dos deslocamentos e fica limitada ao piso. Não há Move real nessa simulação. Escadas, paredes, teto, plataformas, dimensões da cápsula, obstáculos, comandos arbitrários, impulsos externos e outras interações da cena exigem Play Mode. A prévia usa o estado de apoio e o pedido explícito para estimar o controle linear aéreo. A troca de controle no passo de lançamento automático ou armazenado pode diferir da previsão feita por PlayerMovement.

## API e Inspector de MovementComponent

Todas as dez configurações são públicas para leitura e escrita. Use valores finitos. A API e o Inspector limitam as retenções ao intervalo fechado de zero a um, as magnitudes a valores não negativos e o limiar angular ao intervalo de zero a 180°. Os quatro modificadores vetoriais existentes continuam independentes e admitem os sinais documentados em [JumpComponent](JumpComponent.md).

| Propriedade | Padrão | Unidade e domínio | Comportamento |
|---|---:|---|---|
| KeepMomentumToDirectionChange | false | bool | Habilita o giro da parcela voluntária. Desligado usa as correções lineares clássicas. |
| EnableTurnSpeedLoss | false | bool | Habilita perda por ângulo, somente com o giro ativo. Valores antigos de retenção permanecem salvos, mas inativos até ligar a opção. |
| MomentumRetention | 1 | fração 0–1 | Velocidade mantida por 90° de curva normal. Um preserva, zero consome a parcela no primeiro avanço angular. |
| DirectionChangeSpeed | 360 | °/s, ≥ 0 | Teto angular. Zero usa o controle clássico. |
| DirectionChangeAcceleration | 1440 | °/s², ≥ 0 | Rampa até o pico angular. Zero permite entrada instantânea na velocidade de giro possível. |
| DirectionChangeDeceleration | 1440 | °/s², ≥ 0 | Freio angular para chegar alinhado. Zero mantém a rotação até o alinhamento e para imediatamente. |
| ReverseDirectionThreshold | 150 | graus, 0–180 | A partir desse ângulo inicial, inclusive, usa a regra de inversão. Zero classifica toda curva. |
| ReverseMomentumRetention | 0,25 | fração 0–1 | Velocidade mantida por 180° de inversão, em substituição à retenção normal. |
| AirDirectionChangeMultiplier | 0,4 | fator ≥ 0 | Multiplica teto e ambas as rampas angulares sem apoio ou com Y positivo. Zero suspende o giro no ar. Acima de um aumenta a autoridade angular. |
| MinimumMomentumSpeed | 0,1 | m/s, ≥ 0 | Abaixo desse módulo voluntário o controle volta ao convencional. Zero mantém apenas a proteção numérica perto do repouso. |

### Consultas de execução somente leitura

| Propriedade | Unidade | Interpretação |
|---|---|---|
| VoluntaryVelocity | m/s | Parcela XZ atribuível ao controle e ainda disponível após resistência e contatos. Começa em zero. |
| EffectiveTargetVelocity | m/s | TargetVelocity multiplicado componente a componente por SpeedMultiplier em espaço global. Zero sem alvo. |
| CurrentDirectionChangeSpeed | °/s | Módulo da velocidade angular da curva, zero ao encerrar. |
| DirectionChangeAngle | graus | Ângulo restante calculado na correção voluntária, antes de resistência e contatos. Pode ser recalculado no passo seguinte. |
| IsChangingDirection | bool | Existe uma transição angular pendente, inclusive durante suspensão aérea. |
| IsReversing | bool | A transição pendente foi classificada como inversão. |

```csharp
movement.KeepMomentumToDirectionChange = true;
movement.EnableTurnSpeedLoss = false; // Só a direção muda.
movement.DirectionChangeSpeed = 540f;
movement.AirDirectionChangeMultiplier = 0.5f;

// Em Update, com a direção já convertida para espaço global.
movement.SetHorizontalTargetVelocity(worldDirection * movement.MaxSpeed);

// Na liberação, peça frenagem.
movement.SetHorizontalTargetVelocity(Vector3.zero);
```

ClearTargetVelocity tem outro propósito. Remove o controlador voluntário e deixa a entidade em inércia, sujeita às forças e à resistência. PlayerMovement envia alvo zero quando o comando é liberado e preserva a frenagem convencional, inclusive os parâmetros por eixo.

## Processamento e limites

### Origem da velocidade

Velocity permanece a fonte física única. VoluntaryVelocity registra a parcela acumulada das correções XZ do controlador. Não integra posição. A cada passo, cada componente dessa parcela é limitado ao intervalo entre zero e a velocidade efetiva do mesmo eixo, mantendo o sinal. Uma força contrária pode consumir essa parcela. Um impulso externo nunca a aumenta diretamente. A regra é conservadora quando forças opostas se cancelam. A contribuição cancelada não fica armazenada para ressurgir em outra curva.

A ordem de movimento é a seguinte.

1. BeforeIntegration processa o salto. O alvo é limitado por MaxSpeed e recebe SpeedMultiplier por eixo.
2. Sem intenção XZ, abaixo da velocidade mínima, com controle linear negativo ou com giro desligado, GetLinearDelta calcula diretamente a correção convencional. Soltar o controle sempre usa a frenagem original.
3. Durante o giro, calcula-se o arco. Se a perda estiver habilitada, aplica-se a retenção somente ao módulo voluntário anterior. Para calcular quanto acelerar ou frear, GetLinearDelta recebe esse módulo alinhado ao rumo solicitado, como em uma reta. A projeção da correção nesse rumo determina o ganho linear do passo. Os modificadores usam os eixos globais da direção pedida. O módulo atualizado segue o rumo atingido pelo giro. Só a diferença em relação à parcela voluntária anterior é aplicada em XZ. Não há espera pelo alinhamento, uma segunda aceleração ou rotação do impulso externo. O alvo horizontal do jogador mantém Y fora do controle.
4. Soma-se a correção à velocidade e integram-se as forças externas uma vez. Drag por eixo afeta tanto o resultado como a parcela voluntária. Arrasto anisotrópico pode alterar a direção. Drag negativo continua podendo amplificar a velocidade.
5. CharacterController.Move resolve contatos reais. A projeção da velocidade contra a normal também descarta a parcela bloqueada e encerra o giro. Se o controlador reportar Sides sem fornecer uma normal lateral utilizável, o modo de conservação usa o deslocamento horizontal rejeitado como aproximação. Essa aproximação pode ser menos precisa em cantos com múltiplos contatos. Nenhum valor de velocidade inicial da curva é restaurado.

### Perfil angular e perda

O menor arco é calculado com produto escalar e produto vetorial. Em 180° exatos, reaproveita o sentido anterior se disponível ou escolhe o giro positivo em torno de Y. Ao trocar de sentido, a velocidade angular recomeça em zero. Ao mudar o rumo alvo, a classificação de inversão é recalculada. Se o alvo permanecer fixo, a classificação dura até completar a curva, mesmo após cruzar o limiar de saída.

A velocidade angular segue uma rampa de aceleração, um trecho opcional no teto e uma rampa de frenagem. O pico considera a distância angular disponível e o espaço necessário para frear. A integração percorre as frações dessas fases contidas no passo e limita o ângulo ao arco restante. A direção gira por Quaternion.AngleAxis. Apenas com EnableTurnSpeedLoss ativo, a magnitude adquirida recebe uma perda por ângulo efetivamente percorrido.

```text
fator normal   = MomentumRetention        ^ (graus percorridos / 90)
fator inversão = ReverseMomentumRetention ^ (graus percorridos / 180)
```

Um passo sem giro tem fator um. Em uma curva de 45° com retenção 0,81, o fator acumulado sobre a velocidade de entrada é 0,9. Em uma inversão de 180° com retenção 0,25, é 0,25. Esses fatores descrevem apenas a dissipação. O motor continua acelerando a cada passo, portanto a velocidade observada pode ser maior. Ao dividir o mesmo arco em passos, o produto dos fatores se mantém. A velocidade e a posição medidas ainda dependem da amostragem dos comandos, resistência, frenagem, aceleração e contatos.

### Receitas de verificação

- Curva livre. Use MaxSpeed 5, aceleração 12, Drag zero e retenção 1. Parta em +Z e vire 90° após um segundo. O módulo fica em 5 m/s durante a curva. Com as rampas padrão a transição dura 0,5 s.
- Inversão. Use o mesmo cenário com 180°. O perfil padrão termina em 0,75 s. Com a perda desligada, mantenha 5 m/s também durante a inversão.
- Salto. Programe o salto em 0,9 s e a curva em 1 s. A altura e a velocidade Y permanecem iguais às da referência clássica. O fator aéreo altera apenas a resposta angular.
- Parada. Solte o comando durante a curva. A frenagem passa a seguir os eixos de Deceleration. Taxas de frenagem e Drag ambos nulos permitem inércia. Quando a velocidade física XZ chega ao repouso (até 0,00001 m/s), o sistema zera a parcela voluntária e descarta alvo angular, velocidade angular, sentido e inversão, inclusive no ar. Esse limite numérico não corta a velocidade Y nem apaga o comando. O próximo passo acelera normalmente se houver intenção de movimento. Minimum Momentum Speed só seleciona o tipo de controle durante o movimento.

Execute **Window → General → Test Runner → EditMode → MovementDirectionTests**. A suíte compara 30, 60 e 120 Hz, retenção, impulsos, queda, parada, resistência, cópia da prévia, Undo e uma parede com e sem deslizamento lateral. A suíte JumpComponentTests cobre o salto separadamente.
