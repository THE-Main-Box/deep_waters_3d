# Alterações, verificação e limites

## Registro desta etapa

- ConstructionWindow recebeu Wiring, busca de dispositivos, preview de sinais, validação, guias de colisão, montagem por superfície, restrições locais e associação entre Props. ConstructionDevices inclui estimativa de empuxo por grupo e frustum articulado.
- Moonpools passaram a ser uma lista por Node. FormerlySerializedAs lê o campo pool anterior. OnAfterDeserialize conserva o par de IDs e identifica os cortes anônimos compatíveis pelo piso e dimensões. O ID interior também identifica a piscina e os dois cortes. Um rascunho duplicado cria novas pontas ao aplicar. A primeira gravação converte para a lista. Guarde uma cópia se precisar voltar à versão anterior.
- A espessura da caixa periférica interna avançava para dentro da cabine. A face de contato agora coincide com o painel. O material fica fora do espaço habitável. Divisórias compartilhadas mantêm uma única caixa centrada. Wall Thickness continua em metros, padrão 0,1. O portal continua com caixa física de 0,025 m e estado sólido ou trigger conforme a travessia.
- PortalRenderer tinha descarte unilateral na passagem do olho pelo plano e inversão da normal da projeção nesse limite. Visual transition em cada anchor (0 a 0,1 m, padrão 0,025) tolera a aproximação, desloca apenas a superfície quando o olho está dentro do retângulo e evita o recorte oblíquo na singularidade. Não altera largura, altura ou transformação física. O efeito visual ainda requer inspeção.
- Os novos dispositivos usam o registro por estrutura. O grafo consome tipos numéricos, booleanos, eventos, vetores de duas e três componentes. O console mantém o estilo dos monitores físicos e usa o mesmo feed no painel grande.
- WiringDemo e WiringTest foram gerados separadamente a partir de NavigationDemo e NavigationTest. A segunda sala desloca a montagem de popa em 5 m. A cena principal e os originais permanecem disponíveis.

## Repetir os testes

Use Unity 6000.5.10f1 e **Window → General → Test Runner → EditMode → Run All** com suporte gráfico. Alguns casos entram em Play Mode. Em uma cópia sem outra instância aberta execute o binário Unity com os argumentos abaixo.

```sh
Unity -batchmode -projectPath "$PWD" -runTests -testPlatform EditMode -testResults /tmp/wiring.xml -logFile /tmp/wiring.log
```

A opção -nographics impede testes de Scene View e captura. O pacote de editor com.unity.ai.assistant 2.9.0-pre.2 chegou a produzir erro de conexão com código 132 durante testes sem relação com IA. A verificação isolada removeu essa dependência apenas na cópia temporária. O manifesto distribuído foi mantido.

A suíte cobre mistura, pulsos, acionamento único, Rate com dois passos de tempo, ciclos, cópia antiga, cortes independentes, montagem relativa, limites da câmera e alimentação vetorial sem console. Em Play Mode o teste de integração instancia o blueprint com SubmarineComponent, mede o efeito de um tanque no centro de massa, confere volume de 148 m³ e verifica a retirada de uma contribuição. A suíte existente cobre também passagem, líquidos, interação, inventário, movimento, sonar e propulsor avulso.

## Resultado registrado

Em 30/12/2026 (Bahia), Unity 6000.5.10f1 compilou a cópia isolada com gráficos e concluiu 166 casos, incluindo 17 de ConstructionLogicTests. Todos passaram, sem casos ignorados. O teste DemoMassAndLocalCommand entrou em Play Mode e verificou também a saída do console, o cursor, a troca de projeção sem ping e o estado do botão após nova resolução. Isso cobre o blueprint instanciado pelo teste. A cena WiringTest ainda precisa de uma sessão de pilotagem manual. O teste de sonar compara contagens, sem garantir fidelidade visual de ecos em todos os ângulos.

## Roteiro manual pendente

1. Duplique WiringDemo e abra em Tools → Deep Waters → Construction. Selecione Both. Remova uma piscina e confira a outra e o corte manual de uma terceira célula. Desfaça, refaça, mova, duplique para um andar válido, salve e reabra. Confira os IDs e tente sobrepor os poços.
2. Com Collider and portal guides, observe caixas ciano, Props amarelas, triggers verdes quando presentes e transição magenta. Percorra quinas, junções, paredes e bordas. Atravesse em ambos os sentidos devagar, pare, olhe lateralmente, recue e atravesse rápido carregando a caixa. Repita com casco livre, portais próximos, horizontais e verticais. Procure frestas, paredes visíveis através da abertura e colisões em área livre.
3. Prenda um botão num console, altere escala e orientação, teste a grade nas bordas, remova a superfície e tente cruzar uma abertura. Compare posição pedida e obtida. Teste Save, Revert e Undo.
4. Teste motores em combinação, remapeie, saia segurando comandos e reabra. Alterne sonar 2D e 3D com ecos em alturas distintas, compare zoom, contraste, direção e sinal com o monitor físico. Confira o contexto de água de cada câmera. Observe a inclinação com apenas um lastro cheio. Repita com duas cópias do veículo.

## Limites conhecidos

- Validate blueprint é uma auditoria manual. Não impede todas as gravações nem localiza automaticamente cada problema. A verificação de proximidade da abertura usa dimensões aproximadas e ignora rotação e geometria detalhada do prefab. O bloqueio de superfície verifica suporte durante manipulação. Não há classificação completa de interferências, superfície por triângulo, grade tangencial ou herança de escala. Evite combinar um plano fixo no Node com pai móvel.
- A lista de Wiring alcança todos os Nodes. A visualização espacial se limita às representações do Node ativo. O seletor mostra também combinações incompatíveis e explica o erro antes da confirmação. O preview é manual e não simula rampas, movimento de líquido ou todos os estados mecânicos. Eventos persistentes são recalculados em passos físicos. Não há porta inteira dedicada.
- O vínculo funcional dos grupos editáveis ainda reside em ConsoleSettings. CommandController e CommandInput aceitam fontes externas em código. O remapeamento interativo é de teclado. Vetores usam caminhos configurados no editor. A expansão usa o painel de pilotagem. Não há janela independente para cada monitor nem escala ajustável no radar compacto.
- As alterações físicas de Moonpools recompõem o Node ativo. Os cortes preservados mantêm IDs e configurações, mas os objetos gerados podem ser recriados. A redução de artefatos, ausência de tunneling, ergonomia de operação e custo em veículos grandes requerem testes manuais.

Após o ajuste de permanência na borda, a suíte completa passou com 168 casos na cópia isolada. Os 19 casos de PassageTests também passaram separadamente. Os dois novos casos cobrem 360 passos de contato, deslizamento e recuo antes dos 20 cm de afastamento, incluindo saída junto ao piso horizontal. A inspeção visual com o jogador ainda está pendente.
