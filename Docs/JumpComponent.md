# Ajuste de salto em Deepwaters Descent

Veja também [Movement Lab e conservação de momentum](MovementLab.md) para editar o salto e simular a trajetória dentro do Unity Editor.

No Inspector e na aba Salto, use **Mostrar explicações** para consultar os efeitos e unidades abaixo de cada campo. **Abrir guia** abre este arquivo. Se a dificuldade estiver em acelerar no ar, ajuste Air Control no PlayerMovement. Para alterar a rapidez da curva no ar, ajuste Air Direction Change Multiplier no MovementComponent.

## Montagem e migração

No objeto da entidade use `CharacterController`, `MovementComponent` e `JumpComponent`. Para o jogador, mantenha também `PlayerInputReader` e `PlayerMovement`. Confira os componentes nas instâncias antigas antes de entrar em Play Mode. Em entidades sem jogador, um controlador qualquer pode enviar pedidos. Não há dependência de câmera ou Rigidbody.

Selecione uma entidade ativa durante o Play Mode. As seções superiores do Inspector editam configuração. Expanda **Dados de execução (4 Hz)** para consultar o estado em seleção única. O painel começa fechado e só lê os dados enquanto aberto. A opção **Mostrar explicações** tem preferências separadas para edição e jogo. Os valores em jogo não são serializados. Ajustes feitos apenas durante Play Mode geralmente se perdem ao sair.

Os nomes antigos dos campos automáticos foram preservados por `FormerlySerializedAs`. O antigo `TerminalVelocity` limitava os dois sentidos, apesar de só governar contribuições do salto. Seu valor migra para `MaxRiseSpeed`. O novo `MaxFallSpeed` começa desligado para preservar a queda livre. A SampleScene já usa os novos campos e pode ter ajustes diferentes dos padrões. Os padrões abaixo descrevem um componente novo.

## Arquitetura e ordem de execução

1. PlayerInputReader fornece Move. PlayerMovement.Update (ordem 100) calcula o alvo XZ com o yaw do jogador, limita a diagonal, envia a borda positiva em Y, o estado mantido e a liberação. Y negativo solicita queda rápida quando habilitada. O controle horizontal usa a previsão interna de lançamento para aplicar Air Control inclusive no primeiro passo de um salto armazenado.
2. Em MovementComponent.LateUpdate, um passo válido abre BeforeIntegration. JumpComponent usa o contato confirmado pelo último Move. Um pedido novo substitui o anterior. Testa pedido, buffer ou repetição terrestre, vagas e cooldown.
3. Ao autorizar, consome uma vaga, encerra a queda rápida, reinicia os tempos do salto e aplica o reset e o modo apenas em Y. O bônus e o modo ficam fixados para esse lançamento.
4. Processa liberação elegível, aceleração sustentada e freio de subida. Define a contribuição de queda e o fator de ápice para esse passo. Atualiza relógios em segundos de jogo com deltaTime. Sem passo (pausa ou controller desativado) não há consumo.
5. MovementComponent consome contribuições, lê Physics.gravity se UseGravity, ajusta só a contribuição vertical local, soma o controle voluntário e integra uma vez. Aplica Drag por eixo, calcula deslocamento e chama CharacterController.Move. Corrige a velocidade pelas colisões e emite AfterMove.
6. JumpComponent confirma apoio, saída da plataforma, teto e término. Um pouso pode autorizar um pedido retido na próxima integração. Nenhum segundo Move ocorre no mesmo passo.

## Propriedades de configuração

Todos os escalares devem ser finitos. Magnitudes negativas são inválidas e normalizadas a zero pela API. Frações são limitadas a [0, 1] e a contagem mínima é um. Booleanos aceitam somente true e false. Unidades seguem o eixo Y global positivo para cima. Campos de tempo usam segundos de simulação. Os limites configurados como zero ficam desligados.

### Launch

| Configuração | Padrão | Domínio | Efeito |
|---|---|---|---|
| JumpMode | Impulse | 4 modos | Escolhe a operação de partida. Sustained usa aceleração em vez de impulso. |
| JumpSpeed | 5 | real finito | m/s. Incremento em Impulse ou valor absoluto em VelocityOverride, antes do fator. Zero não adiciona impulso. Negativo aponta para baixo. |
| JumpAcceleration | 20 | real finito | m/s². Só em Sustained, multiplicada pelo fator de salto. Zero desliga o motor. Negativo empurra para baixo. |
| TargetRiseSpeed | 0 | ≥ 0 | m/s. Alvo suave da aceleração sustentada positiva. Zero dispensa o alvo. Não freia excesso. |
| JumpDeceleration | 0 | ≥ 0 | m/s². Freio na subida ativa. Zero desliga. ReleaseDeceleration positiva o substitui após soltar. |
| MaxRiseSpeed | 0 | ≥ 0 | m/s. Teto das contribuições ascendentes do salto. Zero desliga. Não corta excesso anterior. |
| JumpMultiplier | 1 | real finito | Fator do modo. Zero anula seu termo. Negativo inverte o sentido. Combina com AirJumpMultiplier. |
| VerticalVelocityMultiplier | 1 | real finito | Fator da velocidade Y após reset, uma vez. Zero descarta a velocidade. Negativo inverte. Override ignora. |
| VerticalVelocityResetMode | NegativeOnly | 4 modos | Seleciona o sinal descartado antes do lançamento. None preserva ambos. |
| RequireGrounded | true | bool | Exige apoio ou tolerância para usar o primeiro salto. Desligado permite iniciá-lo no ar. |

### Timing and input

| Configuração | Padrão | Domínio | Efeito |
|---|---|---|---|
| MinJumpDuration | 0 | ≥ 0 | s. Protege contra liberação voluntária. Zero permite corte imediato. Não prolonga o motor nem vence colisões. |
| MaxJumpDuration | 0.3 | ≥ 0 | s. Duração do motor Sustained. Zero desliga a aceleração. Não encerra a trajetória. |
| JumpCooldown | 0 | ≥ 0 | s. Intervalo mínimo entre autorizações, inclusive no ar e após pouso. Zero desliga. |
| CoyoteTime | 0.12 | ≥ 0 | s. Janela terrestre após sair de uma borda sem saltar. Zero desliga. |
| JumpBufferTime | 0.12 | ≥ 0 | s. Validade de um pedido recusado. Zero tenta apenas no próximo processamento. |

### Release

| Configuração | Padrão | Domínio | Efeito |
|---|---|---|---|
| EnableJumpCut | false | bool | Habilita corte instantâneo único ao soltar na subida após o mínimo. |
| JumpCutMultiplier | 0.5 | 0 a 1 | Fração de subida mantida no corte. Zero elimina a subida. Um preserva. |
| ReleaseDeceleration | 0 | ≥ 0 | m/s². Freio progressivo após soltar. Zero mantém o freio normal. Independe do corte. |

### Jump budget

| Configuração | Padrão | Domínio | Efeito |
|---|---|---|---|
| MaxJumpCount | 1 | inteiro ≥ 1 | Saltos totais por ciclo, incluindo o terrestre. Um impede saltos adicionais. |
| AirJumpMultiplier | 1 | real finito | Fator extra só a partir do segundo salto. Zero anula o termo do modo. Negativo inverte. |
| AutoJump | false | bool | Repete apenas em apoio válido enquanto mantido. Não gasta saltos aéreos. |

### Descent

| Configuração | Padrão | Domínio | Efeito |
|---|---|---|---|
| FallAcceleration | 0 | ≥ 0 | m/s². Aceleração adicional para baixo na queda. Zero desliga. Soma à gravidade local. |
| MaxFallSpeed | 0 | ≥ 0 | m/s. Limite local da queda normal e das contribuições negativas do salto. Zero desliga. |
| EnableFastFall | false | bool | Permite solicitar queda rápida durante a descida. |
| FastFallAcceleration | 25 | ≥ 0 | m/s². Aceleração extra somada a FallAcceleration na queda rápida. Zero não acrescenta força. |
| MaxFastFallSpeed | 0 | ≥ 0 | m/s. Substitui MaxFallSpeed na queda rápida. Zero remove o limite nessa fase. |

### Apex

| Configuração | Padrão | Domínio | Efeito |
|---|---|---|---|
| EnableApexHang | false | bool | Suaviza uma passagem pelo ápice de um salto com subida observada. |
| ApexThreshold | 1 | ≥ 0 | m/s. Faixa simétrica em torno de zero. Zero desliga a janela. |
| ApexAccelerationModifier | 0.5 | 0 a 1 | Fração da gravidade vertical e do reforço de queda durante o ápice. Zero suspende essas forças. Um preserva. |
| MaxApexDuration | 0.1 | ≥ 0 | s. Tempo máximo por salto perto do ápice. Zero desliga. |

## Modos e cálculos

Seja **v** a velocidade Y após reset. None mantém o valor, NegativeOnly descarta valores negativos, PositiveOnly descarta positivos e All zera ambos. O reset só ocorre em autorização. Com NegativeOnly, impulso 6 e fatores unitários, −4 vira 6 e +4 vira 10 antes da gravidade e dos limites.

**u** vale v × VerticalVelocityMultiplier. **f** vale JumpMultiplier no primeiro salto e JumpMultiplier × AirJumpMultiplier nos adicionais. A tabela descreve o lançamento antes dos limites e forças do passo.

| Modo | Velocidade de partida | Motor posterior |
|---|---|---|
| Impulse | u + JumpSpeed × f | Nenhum |
| Sustained | u | JumpAcceleration × f durante a janela ativa |
| VelocityOverride | JumpSpeed × f, substitui a anterior | Nenhum |
| VelocityScale | u × f | Nenhum |

Os parâmetros ausentes da fórmula são ignorados nesse modo. Scale precisa de velocidade residual. All seguido de Scale resulta em zero. Sustained partindo do repouso precisa vencer a gravidade e resistências. TargetRiseSpeed limita quanto o motor pode acrescentar, sem compensar a gravidade automaticamente. MaxRiseSpeed limita o resultado ascendente das operações do salto. Se já houver excesso, o limite permite preservá-lo. Um override, reset, corte ou multiplicador explícito ainda pode alterar essa velocidade.

## Contato, janelas e recursos

- O primeiro apoio vem do CharacterController. Contato Below com Y positivo na decolagem não restaura vagas. Pouso com Y não positivo restaura a contagem, termina o ciclo e mantém o cooldown e o pedido armazenado.
- Em apoio, a tolerância fica carregada. Ao sair naturalmente, começa CoyoteTime. O primeiro salto durante essa janela consome a vaga terrestre com força normal. Um lançamento limpa o relógio e o apoio anterior. Ao expirar, perde-se a primeira vaga se RequireGrounded estiver ligado. Com duas vagas resta uma adicional. Sem exigência de apoio, a primeira também pode ser usada no ar. O pouso restaura o orçamento em ambos os casos.
- RequestJump representa uma pressão. Existe apenas um pedido pendente. JumpBufferTime zero ainda permite a tentativa do passo seguinte. Um pedido recusado aguarda enquanto o tempo restante for positivo. Uma vaga aérea disponível tem prioridade sobre esperar pelo pouso. O cooldown corre a partir da autorização e pode vencer antes do buffer. A autorização é testada no início do passo, com resolução de um frame.
- Soltar preserva o pedido. Um toque já liberado ao pousar ganha o passo inicial e depois obedece ao mínimo e ao corte. Ficar segurando não gera pedidos adicionais, salvo AutoJump em apoio. AutoJump nunca usa uma vaga aérea por conta própria.
- O teto interrompe imediatamente o ciclo mesmo dentro do mínimo. Cancelamento e teto não devolvem vagas. Desabilitar JumpComponent limpa pedidos, comando, tolerância, queda rápida e ciclo, preservando contagem e cooldown congelado até reativação. Um novo apoio válido restaura o orçamento.

## Subida, ápice e descida

- MinJumpDuration posterga a liberação voluntária. MaxJumpDuration encerra apenas o motor sustentado. Se o mínimo for maior, o motor ainda termina no máximo. O último passo é proporcional ao tempo restante. Um salto adicional autorizado inicia outro ciclo mesmo dentro do mínimo anterior.
- Jump Cut multiplica Y positivo uma única vez após soltar. ReleaseDeceleration positiva substitui JumpDeceleration a partir da liberação efetiva. Para corte puro, zere ambos os freios. Para redução progressiva, desligue EnableJumpCut. Ativar ambos combina o corte inicial com o freio posterior. Nenhum freio de subida força velocidade negativa.
- O ápice requer um salto com subida observada, motor encerrado e módulo de Y dentro da faixa. Atua uma vez até sair da faixa ou consumir MaxApexDuration. O último passo pondera a fração de tempo restante. A escala afeta a gravidade local em Y e o reforço descendente. Acelerações externas, Drag e freios continuam independentes. Uma queda comum não abre a janela.
- Durante descida com Y negativo, a queda adicional soma-se à gravidade. Fast Fall exige pedido na fase Falling, acrescenta FastFallAcceleration e troca o limite. Pare o pedido para voltar ao limite normal. Pouso, novo salto e perda da descida interrompem o reforço.
- O limite de queda restringe quanto gravidade local e reforço podem acrescentar juntos naquele passo. Velocidade anterior excessiva permanece. Impulsos externos, AddAcceleration, controle voluntário e Drag operam fora desse orçamento. A velocidade final pode ultrapassar o limite. As contribuições negativas próprias do salto usam MaxFallSpeed separadamente.

## Estado e valores efetivos

Consultas somente leitura. Tempos começam em zero, são não negativos e medidos em segundos. Contagens são inteiras não negativas. Indicadores começam falsos salvo quando o contato, o orçamento ou a velocidade inicial já satisfazem a condição. A origem da velocidade é sempre MovementComponent.

| Consulta | Significado |
|---|---|
| State | Grounded em apoio, Apex durante suavização, Rising com Y positivo e Falling no restante do tempo aéreo, inclusive zero fora do ápice. |
| IsGrounded, IsRising, IsAtApex, IsFalling | Fases físicas mutuamente exclusivas, atualizadas após Move. Falling pode resultar de uma borda sem salto. |
| IsJumping | Da autorização ao pouso, teto ou cancelamento. Outro salto reinicia o ciclo. Continua verdadeiro na queda natural do salto. |
| IsJumpHeld | Intenção contínua. Não equivale a um pedido novo. |
| IsFastFalling | Reforço habilitado e solicitado durante Falling com Y negativo. |
| VerticalVelocity | Y em m/s, qualquer sinal. Zero indica repouso vertical instantâneo. |
| JumpElapsedTime | Tempo do ciclo ativo, volta a zero ao terminar. |
| JumpCooldownTimer | Tempo até liberar outro salto. Zero permite avaliar as vagas. |
| CoyoteTimer, CanCoyoteJump | Tempo de tolerância terrestre e oportunidade correspondente no ar. A autorização final ainda exige cooldown livre. |
| JumpBufferTimer, HasBufferedJump | Tempo restante e presença de pedido retido após a primeira tentativa. Zero remove a retenção. |
| ApexTimer | Tempo consumido nesta passagem. Mantido até encerrar o ciclo. |
| CurrentJumpCount | Saltos realmente autorizados desde o pouso. A perda de uma vaga não conta como salto. |
| RemainingJumpCount | Vagas restantes, descontada eventual perda da primeira. Zero impede o salto. |
| CanJump | Há vaga, integração habilitada e cooldown livre. Independe de pedido. |
| EffectiveJumpMultiplier | Fator adimensional assinado do ciclo. Zero fora do salto ou ao anular o termo do modo. |
| EffectiveMaxFallSpeed | Magnitude vigente em m/s, conforme a queda rápida. Zero desliga o limite. |

## Uso da API

Envie comandos em Update, antes da integração em LateUpdate. Exemplo para um agente que guarda o estado do comando fora do componente.

```csharp
void DriveJump(JumpComponent jump, bool pressed, bool held, bool released, bool down)
{
    if (pressed)
        jump.RequestJump();
    if (released)
        jump.ReleaseJump();
    else
        jump.SetJumpHeld(held);

    if (down && jump.EnableFastFall)
        jump.RequestFastFall();
    else
        jump.StopFastFall();
}
```

RequestJump marca o comando como mantido. Para simular um toque breve envie RequestJump e ReleaseJump no mesmo Update. Consultar CanJump é opcional. Filtrar todos os pedidos por essa consulta impediria o buffer. SetJumpHeld(true) sozinho só pode disparar AutoJump em apoio. ReleaseJump encerra a manutenção quando permitido. CancelJump interrompe o salto e limpa pedidos imediatamente, sem zerar Y nem reembolsar vagas. Para desistir também da queda rápida, chame StopFastFall. Conclusão natural ocorre pelos contatos, sem chamada externa. Código antigo deve trocar TryStartJump por RequestJump e EndJump por ReleaseJump ou CancelJump conforme a intenção. O resultado da autorização é observado após o processamento.

```csharp
jump.MaxJumpCount = 2;
jump.AirJumpMultiplier = 0.8f;
jump.EnableJumpCut = true;
jump.RequestJump(); // Em outro Update, chame ReleaseJump ao soltar.
```

### Interface com MovementComponent

SpeedMultiplier, AccelerationMultiplier e DecelerationMultiplier começam em (1, 1, 1). São fatores adimensionais independentes no alvo, aceleração e frenagem voluntários. Zero anula o termo e negativo inverte a direção da correção ou do alvo. Drag começa em (0, 0, 0) em s⁻¹, age em toda a velocidade após a integração e aceita resistência positiva e amplificação negativa. O ganho negativo por passo é inferior a dois, mas aplicação contínua pode produzir velocidades excessivas. UseGravity começa ligado. MaxSpeed base 5 m/s, aceleração base 12 m/s² e Deceleration (10, 0, 10) m/s² são magnitudes não negativas. Zero elimina a capacidade correspondente. Valores existentes na cena podem diferir.

Velocity, Acceleration e Displacement são respectivamente velocidade resolvida em m/s, aceleração pré-colisão em m/s² e deslocamento solicitado em metros. Começam em zero e admitem ambos os sinais. TargetVelocity em m/s começa zerada e HasTargetVelocity falso distingue inércia de um pedido de parada. IsGrounded e CanMove refletem o controlador e a habilitação. SetVerticalVelocity substitui Y. ApplyImpulse soma m/s. AddAcceleration soma m/s² por um passo. SetTargetVelocity e SetHorizontalTargetVelocity definem alvos persistentes e ClearTargetVelocity devolve a inércia. O alvo horizontal não freia Y. Air Control do jogador (0 a 1, padrão 0,3) escala o controle voluntário em voo.

## Referências de ajuste manual

Comece com os padrões de um componente novo, gravidade global normal para baixo e Drag zerado. Os valores usam as unidades da tabela. Cada linha é independente.

| Sensação | Alterações |
|---|---|
| Padrão | Impulse, JumpSpeed 5, MaxRiseSpeed 0 |
| Rápido e responsivo | JumpSpeed 5,5, JumpDeceleration 5, FallAcceleration 14, CoyoteTime 0,1, JumpBufferTime 0,15 |
| Pesado | JumpSpeed 4, JumpDeceleration 3, FallAcceleration 18, MaxFallSpeed 14 |
| Flutuante | JumpSpeed 5, EnableApexHang ligado, ApexThreshold 1,5, ApexAccelerationModifier 0,2, MaxApexDuration 0,22, MaxFallSpeed 3 |
| Altura variável | EnableJumpCut ligado, JumpCutMultiplier 0,45, MinJumpDuration 0,06, ReleaseDeceleration 0 |
| Duplo | MaxJumpCount 2, AirJumpMultiplier 0,85, JumpCooldown 0,1, NegativeOnly |
| Super Jump | VelocityOverride, JumpSpeed 8, JumpMultiplier 1,5, MaxRiseSpeed 12 |
| Sustentado | Sustained, JumpAcceleration 32, TargetRiseSpeed 7, MinJumpDuration 0,08, MaxJumpDuration 0,35 |

## Validação e limites

Abra Window → General → Test Runner → EditMode e execute JumpComponentTests. Os testes exercitam o integrador com passos e contatos controlados e incluem um percurso curto com cápsula e caixas reais. Não simulam a leitura física do teclado.

O sistema trabalha no eixo Y global. Apoio depende de Move, por isso pode faltar até o primeiro deslocamento, especialmente com gravidade desligada. A temporização usa segundos, mas a detecção do ápice, a autorização e os cortes ocorrem nas fronteiras de frames. Passos grandes podem saltar uma faixa de ápice estreita. Drag, controle voluntário e resolução discreta podem alterar a altura medida. Um comando pressionado e solto entre duas leituras de Move pode passar despercebido. Configure em Play Mode e confira as fases antes de salvar ajustes manualmente.

A migração dos nomes anteriores foi verificada ao abrir uma cópia da SampleScene com seu prefab no Unity 6000.5.10f1. Importar um objeto JSON com as chaves antigas via FromJsonOverwrite não reproduziu essa migração. Para ferramentas externas que leem JSON, converta explicitamente as chaves para os nomes dos campos atuais, como `jumpAcceleration` e `maxRiseSpeed`.
