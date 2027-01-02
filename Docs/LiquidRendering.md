# Renderização de líquidos

Unity 6000.5.10f1, URP 17.5 e Render Graph. A renderização funciona em Play Mode nas câmeras de jogo configuradas. A [física](LiquidPhysics.md) pode funcionar sozinha.

## Teste rápido

Abra **Assets → Scenes → LiquidPhysicsTest** e entre em Play. Olhe para a piscina com o mouse, avance com W, desça com C e suba com Espaço. Olhe para cima do fundo da piscina. As três referências iguais em X = −4 e Z = 6 têm centros a 1, 3 e 5 metros de profundidade. São apenas malhas opacas. A grade antiga está desativada. As seis primitivas físicas e o sensor original permanecem.

Ative **Show Debug** em Main Camera para conferir a região, a profundidade, a proximidade da superfície e os efeitos ativos. Use **Show Gizmos** no Liquid Renderer e ligue Gizmos na aba Scene para ver o volume ciano e o nível amarelo. O nível de repouso da piscina é Y = 0.

## Configurar o Ocean sem arrastar

Atalho no Editor com **Ocean** selecionado → **Tools → Deep Waters → Água dinâmica**. Confira [o que o comando configura](LiquidPhysics.md#água-dinâmica-em-um-comando). O procedimento manual abaixo também continua disponível.

1. Abra SampleScene. Na Hierarchy selecione **Ocean**. Confira o asset **Water** no Liquid Component pelo círculo do seletor. Expanda **OceanRegion** e confira o Box Collider ativo e **Has Surface**. A caixa deve ficar vertical, com rotação apenas em Y.
2. Selecione **Ocean → Add Component → Liquid Renderer**. O componente encontra o Liquid Component local e suas regiões. Mantenha Render Surface ativo. Adicione **Liquid Surface** em **OceanRegion** para ondas físicas. Para os 256 m da região atual, experimente Resolution 192 no renderer, 193 × 193 pontos na região, Interaction Radius 3 m e Simulation Rate 30 Hz. Aumente a resolução apenas para melhorar a silhueta. As normais são calculadas por pixel.
3. Selecione a **Main Camera** da instância do Player e use **Add Component → Liquid Camera**. Confira se o Culling Mask inclui a camada de Ocean. Não é preciso editar o prefab, cadastrar Renderer Features, arrastar materiais ou configurar outra câmera. Só grave a cena quando quiser conservar a configuração.
4. Entre em Play. Se desejar a cor da piscina, ative Override Surface Color e use RGB (0,055, 0,51, 0,59), alpha 1. A cor do Water existente é azul puro. A câmera do minimapa não precisa do componente. O sonar desenha seus pontos em outra textura.
5. Para testar um visual próprio, duplique Water com Ctrl+D, renomeie a cópia e use o círculo de **Visual Override** para selecioná-la. Somente os parâmetros visuais da cópia são lidos. O asset de física continua no Liquid Component. Edições de assets no Inspector inclusive em Play podem persistir.

## Dados e API

**Liquid** armazena os padrões. **LiquidRenderer** controla a instância. Desative o renderer para ocultar a água por completo ou apenas Render Surface para manter o meio óptico sem face livre. Can Interact só controla a física. A região e seu Box Collider precisam estar ativos. Não é necessário adicionar LiquidInteractionComponent aos objetos que se deseja ver debaixo d'água.

Em Play, para uma alteração temporária, use a cópia privada da instância. Ela tem precedência sobre Visual Override até a destruição do renderer. A propriedade Visuals retorna a configuração em uso, que pode ser compartilhada. Override Surface Color tem precedência sobre a cor base.

```csharp
var rendererAgua = GetComponent<LiquidRenderer>();
var visual = rendererAgua.InstanceVisuals();
visual.enableUnderwaterFog = true;
visual.underwaterFogDensity = 0.08f;
visual.enableVisualWaves = false;
```

**LiquidCamera** usa a posição do olho no início da renderização. Refresh() permite consultar antes do desenho em Play. CurrentRegion, CurrentLiquid (asset físico), CameraDepth em metros e SurfaceHeight em Y global descrevem a região escolhida. Sem região os números retornam zero. IsUnderwater conserva o estado anterior dentro da margem Hysteresis junto à superfície livre, inclusive após sair alguns centímetros. NearSurface identifica essa faixa. O primeiro teste usa a posição exata. A composição por pixel continua geométrica para evitar que toda a imagem mude de uma só vez.

## Superfície e parâmetros

O material de cada câmera é criado automaticamente com **Assets/Materials/Liquid/Resources/DeepWatersLiquid.shader**. As regiões da mesma instância usam uma única malha unitária com 1 a 254 divisões por eixo, reconstruída ao mudar Resolution. O passe transforma cada retângulo para a posição, orientação e dimensões da caixa. Apenas regiões com Has Surface geram faces. O shader descarta faces coincidentes de menor prioridade e áreas cobertas por um volume superior.

- Base Color define a cor e seu alpha multiplica Surface Opacity, ambos entre 0 e 1. Specular Intensity controla o brilho da luz principal. Enable Reflection e Reflection Intensity controlam uma aproximação Fresnel com luz ambiente e gradiente de horizonte. Não há reflexo exato da cena.
- Enable Refraction solicita a imagem opaca da URP. Refraction Intensity controla o deslocamento em UV até 0,1. Há custo de cópia quando a URP ainda não oferece essa textura. O efeito depende da inclinação da normal e pode mostrar artefatos em silhuetas. A opacidade zero ainda permite desvio da imagem se a refração estiver ativa.
- Em regiões sem simulação ativa, Enable Visual Waves combina quatro ondas em XZ mundial orientadas por Wave Direction. Wave Amplitude limita a altura em metros, Wave Frequency define os ciclos/m da ondulação mais curta e Wave Speed controla a velocidade em m/s. O deslocamento perde intensidade quando há menos de cinco divisões de malha por ciclo e desaparece perto de duas. Detalhes menores continuam nas normais até o limite de resolução da imagem, reduzindo grades e cintilação à distância. Normal Strength escala a inclinação usada na iluminação. As faces inferiores invertem a normal. Frequências iguais mantêm a fase entre regiões com os mesmos parâmetros. Tesselações muito diferentes podem deixar frestas. Use uma amplitude pequena perto da câmera.
- Com [superfície dinâmica](LiquidPhysics.md#superfície-dinâmica), o shader usa as alturas físicas no lugar das senoides. LiquidSurfaceRenderer reúne as regiões visíveis em uma textura RFloat por câmera. A textura cresce quando necessário e só recebe upload quando há alterações. O shader amostra as alturas nos vértices e calcula as inclinações por diferenças centrais nos fragmentos. Normal Strength continua disponível. Para alinhar os vértices aos pontos físicos, use Resolution igual ao número de pontos menos um em grids quadrados.

## Transmissão e limites

Um passe URP antes dos transparentes usa a profundidade opaca para reconstruir a posição mundial. A interseção do segmento olho–fragmento com caixas orientadas fornece a distância molhada. Intervalos da mesma instância são unidos, inclusive se separados por partes secas. A instância mais próxima vence no raio. Em empates a maior Priority vence, seguida da ordem de registro. Volumes sobrepostos com visuais diferentes não se misturam. Para regiões sem superfície livre usa-se a maior altura livre ativa da instância ou Reference Height global se nenhuma existir.

1. Enable Depth Darkening aplica max(Minimum Light, exp(−Depth Darkening × profundidade)) apenas ao ponto final submerso. O mínimo vale apenas para esta etapa.
2. Enable Light Absorption multiplica por exp(−Light Absorption × distância molhada).
3. Enable Water Tint aproxima a cor de Water Tint com peso Water Tint Intensity × (1 − exp(−distância / 4)).
4. Enable Underwater Fog mistura o resultado com Underwater Fog Color usando transmissão exp(−Underwater Fog Density × distância). Os três coeficientes de atenuação são em 1/m. As cores de névoa e tonalidade usam RGB. Cada etapa pode ser desligada separadamente.

Os efeitos são compostos sobre a imagem opaca. Não há separação de iluminação ambiente, direta e emissão já gravadas nessa imagem. Transparentes desenhados depois não recebem a mesma atenuação. O ping normalmente é enfileirado depois da água quando a câmera já está ativa. A projeção prevista é perspectiva, sem XR. A linha d'água dinâmica estima uma travessia por caixa com as alturas das extremidades do raio e um refinamento local. Raios rasantes que cruzam várias cristas e o plano de corte próximo podem mostrar discrepâncias. No modo senoidal a óptica usa a caixa plana. A travessia de vários líquidos diferentes no mesmo raio só considera o primeiro para transmissão. Não há suporte a cisalhamento, inclinação do volume ou ordenação exata de várias faces transparentes ao longo do raio.

O passe usa até 16 regiões visíveis por câmera com aviso ao exceder o limite. Há descarte por frustum, uma variante simples para uma região e ordenação de intervalos por pixel para várias. O custo cresce com pixels, sobreposição e quantidade de regiões. Componentes desativados deixam de contribuir. Não há cópia de cor própria, varredura dos objetos do cenário ou material por objeto. O debug textual é opcional.

## Óptica por região

Em **Ocean → OceanRegion → Liquid Region**, ligue **Override Optics**. Durante Play, alterar um dos campos ópticos locais de uma região visível ativa a opção na próxima leitura pela câmera. Não é necessário criar um asset. Antes de entrar em Play, marque a opção explicitamente para usar os valores locais salvos. Desligar restaura a óptica do Liquid Renderer e do Liquid compartilhado. Para alterar o asset em Play, deixe Override Optics desligado. Em Liquid Camera → Show Debug confira a origem e os coeficientes ativos quando estiver submerso. Os campos da região controlam somente o volume, com prioridade sobre os interruptores do asset. Zero desliga a contribuição correspondente. A superfície e a física continuam usando as configurações originais.

Para isolar a névoa, zere Light Absorption, Depth Darkening e Water Tint Intensity, escolha uma cor clara em Underwater Fog Color e compare Underwater Fog Density 0 e 0,2. Para testar a profundidade, volte a densidade a zero, mantenha Minimum Light em 0,02 e varie Depth Darkening entre 0 e 0,3. Observe objetos opacos em alturas diferentes na aba Game com Liquid Camera habilitada.

Quando várias regiões da mesma instância cruzam o raio, cada trecho contribui com a própria absorção, tonalidade e neblina, em ordem de distância. Em trechos sobrepostos a primeira região ocupa o intervalo comum. A região do fragmento final fornece seu gradiente vertical.
