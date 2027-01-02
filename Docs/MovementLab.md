# Movement Lab e conservação de momentum

## Fluxo de edição

1. Abra **Tools → Deep Waters → Movement Lab** em Edit Mode. Selecione um GameObject da Hierarchy, um prefab do Project ou use o seletor circular do campo de objeto. A busca inclui o próprio objeto, pais e depois o primeiro filho compatível. Para hierarquias com vários motores, selecione diretamente o objeto que tem o componente desejado.
2. Escolha **Velocidade**, **Salto** ou **Giro**. O eixo X mede segundos. Passe o cursor sobre a área para consultar as coordenadas. Os quadrados amarelos são os pontos disponíveis. Em janelas estreitas, o painel rolável fica abaixo do gráfico. Velocidade e Giro compartilham os campos de movimento. Salto mostra os parâmetros de lançamento e queda mesmo quando o modo selecionado não os usa. Outros ajustes de salto permite preparar saltos adicionais e Fast Fall, que não são executados neste cenário. As setas indicam o eixo de edição.
3. Arraste um quadrado com o botão esquerdo ou edite o campo correspondente à direita. No ápice, a direção predominante dos primeiros pixels define o eixo até soltar. Consulte os tooltips dos campos. Modificadores e opções de visualização ficam nas seções recolhíveis.
4. Confira a curva definitiva após soltar. **Apply** grava de uma vez os campos físicos editados nas três abas. O asterisco indica rascunho. **Revert** relê o alvo inteiro e descarta todas as alterações temporárias. A troca de entidade pede confirmação quando há edições pendentes. Para gravar antes da troca, continue editando, use Apply e selecione novamente o destino.

Funciona com qualquer entidade baseada em `MovementComponent` e seu `CharacterController`, incluindo NPCs. O salto exige `JumpComponent` habilitado no mesmo objeto. Um Rigidbody isolado ou um controlador próprio sem esses componentes não oferece os dados necessários. A ferramenta não depende do Player ou do Input System.

**Apply** usa SerializedObject com um grupo de Undo/Redo. Na instância, preserva overrides de prefab. Selecionar o asset e aplicar grava o próprio prefab, afetando instâncias que herdam esses campos. Prefabs imutáveis e Play Mode têm Apply desativado. Um vetor editado é gravado como campo inteiro. Undo/Redo recarrega o alvo quando o rascunho está limpo. Com alterações pendentes, o rascunho é mantido e a janela avisa. Use Revert após alterar valores pelo Inspector ou a gravidade do projeto. O rascunho é temporário e se perde ao fechar a janela ou recarregar o domínio.

## Como o gráfico calcula os parâmetros

A seleção carrega somente os campos de movimento e salto numa cena de prévia isolada. Essa cópia é a configuração única dos campos e dos pontos. Cada gesto resolve um parâmetro, conserva os outros e gera a curva com o integrador do jogo. As posições de referência do gesto são as da simulação definitiva antes do arraste. Os pontos verticais de trecho usam o instante fixado ao iniciar o gesto e se reposicionam na nova curva após o cálculo. Trechos muito curtos podem não ter amostras suficientes para exibir um ponto intermediário. O resultado pode ficar entre amostras ou ser limitado. A mensagem no rodapé indica limites e cenários incompletos. Quando a inversão não é confiável, use os campos numéricos.

| Gráfico e ponto | Arraste | O que muda e o que fica fixo |
|---|---|---|
| Velocidade · Aceleração | ↕ | Altera MaxAcceleration para atingir o módulo solicitado no instante marcado da arrancada. O alvo limita a velocidade nesse instante. |
| Velocidade · Freio | ↕ | Ajusta Deceleration.z na descida da curva até o limite de desaceleração zero. Funciona mesmo sem parada no horizonte. |
| Salto · Impulso | ↕ | Altera JumpSpeed pela altura durante a subida em Impulse e VelocityOverride. Preserva a frenagem e mantém a amostra na subida. |
| Salto · Aceleração | ↕ | Em Sustained, altera JumpAcceleration durante o motor sem corte, frenagem, Apex Hang nem limites de subida. |
| Salto · Queda | ↕ | Ajusta FallAcceleration pela altura no trecho descendente, mesmo sem pouso visível. Arraste para baixo para intensificar a queda. Aplicam-se as demais condições do ponto Pouso. |
| Velocidade · Arrancada | ↔ | Calcula MaxAcceleration para atingir o patamar no tempo indicado, até o instante de soltar. Conserva MaxSpeed, arrasto e multiplicadores. |
| Velocidade · Velocidade | ↕ | Calcula MaxSpeed para o módulo XZ indicado. O alcance depende da aceleração disponível até soltar. Sem patamar, fica no instante de soltar. |
| Velocidade · Parada | ↔ | Calcula Deceleration.z a partir da velocidade ao soltar. Preserva X e Y. Exige parada observável e multiplicador de frenagem Z positivo. |
| Salto · Ápice | ↕ | Calcula JumpSpeed para a altura pedida, mantendo JumpMultiplier, JumpDeceleration, gravidade e arrasto Y. MaxRiseSpeed positivo limita o lançamento. |
| Salto · Ápice | ↔ | Calcula JumpDeceleration mantendo a velocidade inicial. Não compensa a gravidade com frenagem negativa. A altura também muda. |
| Salto · Pouso | ↔ | Calcula FallAcceleration a partir da primeira amostra descendente. Preserva a subida. Zero é a queda mais lenta disponível. Requer pouso, MaxFallSpeed zero, motor encerrado e Apex Hang desligado. |
| Salto · Motor | ↔ | Ajusta MaxJumpDuration em Sustained, preservando JumpAcceleration e TargetRiseSpeed. Com corte só aparece se o motor terminar antes do corte e os pontos forem distintos. |
| Salto · Corte | ↔ | Com EnableJumpCut ligado simula um toque liberado no lançamento. MinJumpDuration adia o corte até o tempo escolhido, no mínimo um passo e até o ápice observado. JumpCutMultiplier e ReleaseDeceleration ficam fixos. |
| Giro · Fim do giro | ↔ | Calcula DirectionChangeSpeed para o tempo desde o início do giro. Conserva as rampas angulares, o alvo e a aceleração linear. |
| Giro · Retenção | ↕ | Com EnableTurnSpeedLoss e Mostrar retenção, calcula MomentumRetention ou ReverseMomentumRetention conforme a classificação inicial. Mantém o ângulo e o perfil angular. |

**Velocidade** parte do repouso com comando em +Z global até **Soltar em** (1 s). O gráfico mede o módulo, inclusive se SpeedMultiplier.z inverte a direção. Os pontos exigem aceleração efetiva positiva, alvo diferente de zero, arrasto Z não negativo e ausência de gravidade horizontal. Aumente a duração ou o tempo de comando se faltar espaço para atingir o patamar ou parar. Para sair de uma configuração com velocidade zero, edite o campo.

**Salto** lança na origem, sem comando horizontal. Sem corte, mantém o comando até o fim. Impulse e VelocityOverride partem da mesma velocidade zero. Para editar o ápice, use multiplicador positivo, gravidade descendente, arrasto Y não negativo e desligue Apex Hang e Jump Cut. VelocityScale multiplica zero e por isso não gera impulso. Sustained usa aceleração e duração em vez de JumpSpeed. Limites verticais, arrasto, Apex Hang e outras configurações continuam na simulação mesmo se um ponto ficar indisponível.

**Giro** começa em +Z, muda o alvo após 1 s por padrão e mantém o novo comando até o fim. O ângulo de cenário vai de 5° a 180° (padrão 90°). O eixo vertical mede a mudança de rumo voluntária desde o início do giro. Para editar o fim, habilite KeepMomentumToDirectionChange e permita que a transição dure mais de um passo e termine no intervalo. A inversão pressupõe arrastos X e Z iguais, sem gravidade horizontal, aceleração não negativa e controle angular ativo. No modo de retenção o eixo exibe a porcentagem teórica conservada no arco observado, isolando a dissipação. O motor continua acelerando, por isso a porcentagem não equivale à velocidade final em m/s. Se o giro for interrompido ou cair no controle linear, volte à vista de ângulo.

### Relações inversas

Com passo h, arrasto d ≥ 0 e n passos, a integração de aceleração constante usa A = (1 − (1 + dh)⁻ⁿ)/d e B = (nh − A)/d. Com d zero, A = nh e B = n(n + 1)h²/2. A velocidade é v₀(1 + dh)⁻ⁿ + aA e a distância é v₀A + aB. A ferramenta isola a incógnita e remove os multiplicadores do eixo. Na altura, localiza o passo do ápice por busca binária na expressão fechada, no máximo 14 divisões, sem rodar trajetórias candidatas. O tempo do ápice usa a passagem por velocidade zero entre dois passos.

Para o giro de θ graus em T segundos, T = θ/ω + kω, com k igual à metade da soma dos inversos das duas rampas. Rampa zero é instantânea e contribui zero. Usa a raiz menor para ω e limita T ao mínimo 2√(kθ). Para retenção final r entre 0 e 1, o valor salvo é r elevado a (ângulo de referência / θ), com referência de 90° ou 180°. A integração discreta, os multiplicadores e a perda que leva a velocidade abaixo de MinimumMomentumSpeed podem impedir que o ponto final coincida exatamente com o cursor.

## Navegação, precisão e custo

Arraste o fundo ou use o botão do meio para deslocar. A roda amplia em torno do cursor, Shift restringe a X e Ctrl a Y. Em **Limites dos eixos**, informe pares mínimo e máximo crescentes. Navegação manual desliga **Auto Fit**, que reenquadra a cada resultado definitivo. **Reset View** enquadra a curva atual sem mudar parâmetros ou simular. Duração, comando, ângulo, enquadramento e resoluções pertencem à janela.

| Opção | Padrão | Intervalo e efeito |
|---|---:|---|
| Duração | 4 s | 0,5 a 15 s, horizonte do cenário. Início do giro e liberação vão de 0,1 s até 0,1 s antes do fim. |
| Graph Resolution | 256 | 16 a 1024 pontos de desenho, no máximo as amostras disponíveis. |
| Drag Resolution | 64 | 8 até Graph Resolution durante arraste. |
| Grid Density | 8 | 2 a 20 divisões por eixo. |
| Simulation Time Step | 0,01 s | 0,002 a 0,05 s por passo definitivo. Altera a integração e a precisão temporal. |
| Preview Time Step | 0,02 s | 0 a 0,1 s. Zero ou valor menor que o definitivo mantém o passo normal. Passo maior mostra “Prévia aproximada”. |
| Prévias/s | 30 | 1 a 60 atualizações físicas por segundo durante arraste de ponto, conforme disponibilidade do Editor. |
| Max Simulation Steps | 4096 | 32 a 16384 passos. O primeiro limite entre duração e orçamento encerra a simulação. |

Somente a curva visível é calculada. Alterar parâmetros físicos, cenário, aba, passo definitivo ou orçamento invalida o resultado. Update consome alterações pendentes juntas. Layout e Repaint não integram a física. Ao soltar o ponto, uma execução definitiva ignora o limite de prévias. Os buffers crescem conforme necessário e são reutilizados. Zoom, deslocamento, tamanho e resolução mudam a projeção. A grade tem rótulos em cache. Reduzir a resolução pode esconder detalhes entre pontos amostrados, sem afetar os valores físicos.

A prévia usa o integrador, a gravidade global e os eventos de salto existentes. O único contato sintético é o piso plano em Y = 0. A cópia começa apoiada mesmo quando o motor de origem está desabilitado. A simulação encerra ao parar ou pousar, e o giro usa todo o intervalo. Verifique em Play Mode obstáculos, paredes, teto, cápsula, plataformas, impulsos externos, ações adicionais, Fast Fall e comandos reais do Player. A ferramenta não reproduz esses cenários nem monitora a entidade ao vivo.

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

## Verificação

Em **Window → General → Test Runner → EditMode**, execute MovementLabTests para testar o rascunho, Undo/Redo, as inversões, limites, modos de salto e invalidação. MovementDirectionTests e JumpComponentTests cobrem as regras compartilhadas com o runtime.
