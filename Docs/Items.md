# Itens equipados e interação

## Jogar na SampleScene

O Player da cena salva inicia com cinco posições. A primeira contém o objeto filho **Portable Sonar** e as demais ficam livres. O prefab original do Player não inclui essa configuração. O asset de apresentação está em `Assets/Items/Portable Sonar.asset`.

| Comando padrão | Resultado |
|---|---|
| 1 a 5 | Seleciona o slot. Repita o número para desequipar sem remover o item |
| Botão direito | Ação primária do item atual. O sonar emite um ping |
| Shift esquerdo + botão direito | ItemModifier com PrimaryUse. O sonar concentra o ping em cone 3D |
| Botão esquerdo | Ação secundária do item atual. O sonar alterna o mapa superior e a vista 3D |
| Tab | Abre ou fecha a organização de slots e libera ou restaura o cursor |
| Clique esquerdo com inventário aberto | Seleciona ou desseleciona a posição clicada |
| Arraste esquerdo entre posições | Troca os conteúdos. Soltar fora cancela |

Com PlayerGrabController ativo e Primary When Empty habilitado, segure o botão direito com as mãos livres para agarrar. O botão central continua disponível.

O número selecionado permanece o mesmo durante o arraste. Ao mover o sonar de 1 para 4 com 1 selecionado e 4 vazio, a posição 1 fica vazia e o sonar desliga. Selecione 4 para usá-lo novamente. Para trocar dois itens ocupados, arraste um sobre o outro. Ao abrir a organização, o controlador encerra comandos em andamento e suspende a leitura de visão. O clique de organização não dispara a ação secundária. Feche com Tab para usar o item.

### Configurar o inventário

- **Inventory Component → Slots** aceita componentes ItemComponent da cena ou prefabs de item. O índice 0 do Inspector corresponde à tecla 1. Use o seletor circular ou arraste uma referência. Cada referência de prefab gera sua própria instância filha no início. Use uma única posição por instância da cena. Prefira filhos ativos do portador para acompanhar a transformação dele.
- **Initial Slot** começa em 1. Deixe Initial Item do holder vazio quando usar inventário. Se quiser outro tamanho, altere o tamanho de Slots e ajuste os bindings de SelectSlot no mesmo sentido. Cada binding simples dessa Action PassThrough corresponde a um slot pela ordem da lista. Posições sem tecla ainda aceitam clique.
- **Inventory HUD** controla largura, margem inferior e visibilidade da barra fechada. A tecla do inventário vem de ToggleInventory, o ponteiro de InventoryPointer e o arraste do uso secundário. O Item HUD mostra o item e as duas ações no canto superior direito.
- **InventoryComponent** guarda as instâncias e delega o ciclo de uso ao ItemHolderComponent. A API usa índices a partir de zero em GetItem, SelectSlot e SwapSlots. Count e SelectedIndex expõem quantidade e seleção. Changed notifica alterações. Alterações em execução não são salvas entre partidas. Use SelectSlot para trocar de item quando o inventário estiver presente.

## Montar em outra cena

### Criar o tipo de item

1. Na janela Project, selecione uma pasta em Assets. Clique com o botão direito e escolha **Create → Deep Waters → Item Data**. Nomeie o asset como Portable Sonar.
2. Preencha **Id** com `portable-sonar`, **Item Name** com `Portable Sonar` e **Description** com a descrição desejada. O identificador é definido por você. O projeto não mantém um registro de IDs.
3. Para o ícone opcional, use o círculo ao lado de **Icon** e escolha um Sprite. Prefira um sprite retangular sem empacotamento rotacionado.

### Preparar o Player

1. Fora de Play Mode selecione, na Hierarchy, a raiz do Player que já possui PlayerInputReader. Em cada etapa use **Add Component** apenas para componentes ausentes. As dependências podem ser adicionadas automaticamente.
2. Adicione **Item Holder Component**, **Inventory Component**, **Inventory HUD** e **Player Item Controller**. O leitor de input e o holder devem estar no mesmo objeto do controlador.
3. Adicione **Interaction Component** e **Player Interaction Controller**. Clique no círculo de **Interaction Origin**, abra a lista de objetos da cena e escolha o Transform da câmera que representa a mira. Sem referência, o raio parte da raiz e usa seu eixo Z positivo. Nenhum parâmetro da câmera é alterado.
4. **Interaction Range** começa em 3 m. **Interaction Mask** define camadas de colliders elegíveis. **Ignore Self** exclui a raiz e seus filhos. Deixe o componente na raiz para ignorar todo o Player.

### Criar a instância e equipá-la

1. Na Hierarchy, clique com o botão direito no Player e use Create Empty. Nomeie o filho como Portable Sonar e zere a posição e a rotação locais. Adicione Sonar Component, Sonar Renderer e Sonar HUD nesse objeto, sem repetir esses componentes no Player.
2. Adicione **Sonar Item** no mesmo objeto. Ele já é um ItemComponent. No círculo ao lado de **Data**, escolha o asset Portable Sonar na lista de assets. A instância usa exclusivamente os componentes do próprio objeto. Configure alcance, máscara, memória, paleta e HUD nesse filho. Desabilite inicialmente os três componentes do sensor e deixe Sonar Item ativo. O item liga os componentes ao equipar.
3. No Player, abra **Inventory Component → Slots → Element 0**, clique no círculo, escolha a aba de cena e selecione a instância **Sonar Item**. Selecione Initial Slot 1. O campo recebe uma instância ou prefab com ItemComponent. O asset de apresentação fica no campo Data do item.
4. Mantenha **Auto Ping** desligado para uso manual. **Clear Memory On Ping** vem ligado. A cada ping aceito, apaga os ecos anteriores e começa a preencher a grade progressivamente. Pings recusados durante uma emissão mantêm o mapa. Desligue a opção para acumular ecos entre emissões. Expiração, capacidade e uma detecção por célula continuam valendo nos dois modos.
5. Não é necessário adicionar Sonar Test Controls. O adaptador desativa os antigos atalhos P, H e M no emissor durante a execução. O HUD do sonar fica visível enquanto equipado. OnUnequip cancela a emissão e desliga o emissor, renderer e HUD, mesmo com Auto Ping configurado. OnEquip reativa esses componentes e configura a exclusão dos colliders do portador. A memória permanece na instância, sujeita à expiração por tempo de jogo quando reativada.

### Exibir os HUDs e testar

1. Adicione **Item HUD** e **Interaction HUD** no Player. São sobreposições temporárias IMGUI independentes, sem referências de Canvas para preencher. O primeiro exibe o ícone, nome e ações no canto superior direito. O segundo mostra um prompt abaixo do centro da tela. O mapa continua usando seu próprio Canvas e RenderTexture.
2. Entre em Play Mode e dê foco à aba Game. O nome Portable Sonar deve aparecer. Clique com o **botão direito** para emitir um ping. O **botão esquerdo** alterna a vista superior e a expandida. O texto alterna entre Expand View e Collapse View. Para testar a leitura limpa, espere a emissão terminar, mova-se e emita outra.
3. Para testar **E**, prepare um objeto da cena com um collider sólido e uma implementação de IInteractable como a do exemplo abaixo. Um collider sozinho não executa ações. Aponte a câmera a menos de 3 m, verifique o prompt e pressione E. Coloque uma parede entre a câmera e o alvo e confira se a ação fica bloqueada mesmo quando a camada da parede não pertence à máscara.
4. Para usar os itens sem mapa ou interação, os componentes de HUD e os dois fluxos podem ser configurados separadamente. Consulte também [Sonar](Sonar.md).

## Responsabilidades e ciclo

- **PlayerInputReader** possui a instância local de PlayerControls. Expõe Move, Look, PrimaryHeld e SecondaryHeld. Os eventos InteractPressed, PrimaryPressed, PrimaryReleased, SecondaryPressed e SecondaryReleased vêm das fases performed e canceled das Actions Button. As assinaturas internas são feitas uma vez na criação da instância e descartadas com ela.
- **PlayerItemController** assina os quatro eventos de uso ao habilitar, encaminha ao **ItemHolderComponent** e solta comandos ao desabilitar. **PlayerInteractionController** encaminha somente InteractPressed a **InteractionComponent**. Nenhum dos dois interpreta um tipo de ferramenta.
- **ItemData** é um ScriptableObject compartilhado com Id, ItemName, Description e Icon. **ItemComponent** é uma instância da cena, com Data e Holder. Duas instâncias podem consultar o mesmo asset e manter estados diferentes. Para dois sonares independentes, associe um emissor distinto a cada instância.
- **IUsableItem** é opcional. O holder pode equipar um ItemComponent sem ações. Para um item utilizável, derive de ItemComponent e implemente IUsableItem no mesmo script. SonarItem faz isso e delega ao SonarComponent e ao SonarHUD existentes.
- O holder aceita uma instância ativa, livre e já criada. Sem inventário, é possível configurar Initial Item para equipar ao iniciar. EquipItem retorna false para trocas redundantes, inválidas ou reentrantes. Ao trocar, solta usos ativos, chama OnUnequip, limpa o vínculo antigo, atribui CurrentItem e Holder, chama OnEquip e publica ItemChanged. Uma liberação posterior do botão antigo não alcança o novo item. HasItem indica ocupação. Desabilitar o holder ou o item encerra o equipamento. Para voltar a usá-lo após reativar, equipe novamente. Se sobrescrever OnDisable, chame base.OnDisable().
- **ItemHUD** e **InteractionHUD** usam GetBindingDisplayString com o nome do dispositivo. As linhas são recalculadas quando mudam item, textos ou bindings. Retorne strings estáveis em PrimaryDescription, SecondaryDescription e InteractionPrompt, evitando montar strings a cada leitura. Uma descrição de ação vazia oculta a linha.

Exemplo para um NPC ou para uma futura seleção de inventário, com referências obtidas previamente:

```csharp
if (holder.EquipItem(instance))
{
    holder.PrimaryPressed();
    // A entidade decide quando encerrar o uso.
    holder.PrimaryReleased();
    holder.UnequipItem();
}
```

### Implementar ações de uso

OnEquip recebe o holder. Use holder.gameObject para acessar a entidade. OnPrimaryPressed e OnSecondaryPressed são bordas, sem repetição por frame. Para ações imediatas, execute a operação nessa chamada. Para alternar, inverta um bool. Para ações contínuas, marque um bool no pressionamento, processe em Update somente enquanto ativo e limpe no Released. Para carregar, registre Time.time no início e calcule a duração ao soltar. OnUnequip deve encerrar efeitos persistentes, inclusive os alternáveis. A troca produz as mesmas liberações de um botão solto. Esta versão não diferencia cancelamento de disparo ao soltar.

### Implementar um alvo

Exemplo mínimo para teste manual. Crie um script chamado `InteractionExample.cs` com o conteúdo abaixo. Adicione-o pelo Add Component ao objeto com collider sólido ou a um pai desse objeto.

```csharp
using UnityEngine;

public sealed class InteractionExample : MonoBehaviour, IInteractable
{
    public string InteractionPrompt => "Testar interação";
    public bool CanInteract(GameObject actor) => isActiveAndEnabled;
    public void Interact(GameObject actor) => Debug.Log(actor.name + " interagiu com " + name);
}
```

InteractionComponent.DetectTarget consulta sem executar. CurrentTarget e InteractionPrompt descrevem a última detecção válida. Checks Per Second começa em 10 e zero desliga consultas periódicas. TryInteract refaz o raio e consulta CanInteract antes de chamar Interact com a entidade do componente. Use CanInteract sem efeitos colaterais. O raio consulta todas as camadas, ignora triggers e só testa a máscara no primeiro sólido após ignorar a própria hierarquia. A busca por IInteractable começa no collider e sobe pelos pais. Use um comportamento ativo por alvo. Se o buffer de 32 impactos saturar, a tentativa é bloqueada. Posicione a origem fora de obstáculos, pois o raycast da Unity pode ignorar o collider que contém sua origem.

## Alterar controles

Abra **Assets/Input/PlayerControls.inputactions**, mapa **Player**. Interact, PrimaryUse e SecondaryUse são Button com o comportamento padrão. Selecione o binding e use Path ou Listen para alterar o controle. Para criar outra Action use o botão + do mapa, escolha o tipo e adicione o binding. Salve o asset e mantenha Generate C# Class habilitado no Inspector. O Input System gera PlayerControls.cs. Para uma ação nova exponha o evento ou valor correspondente em PlayerInputReader e conecte o controlador interessado. Para alterar apenas a tecla de uma ação existente não é necessário mudar o item ou o HUD. Overrides de execução devem atuar na mesma instância de PrimaryAction, SecondaryAction ou InteractAction exposta pelo leitor.

O inventário não inclui coleta, descarte, empilhamento ou persistência. A configuração de interação ambiental é opcional e separada da barra de itens. Os componentes de teste de interação ficam apenas nos testes. O exemplo acima é opcional e não foi anexado a objetos do projeto.

## Modificador de item

A Action genérica **ItemModifier** já existe. Se estiver migrando uma cópia antiga, abra Assets/Input/PlayerControls.inputactions, selecione Player e procure ItemModifier. Somente se faltar, use **+** em Actions, crie ItemModifier como Button e adicione o binding Keyboard → Left Shift. Use Save Asset. No Inspector do arquivo mantenha Generate C# Class ligado e clique Apply. O Input System gera PlayerControls.cs. Preserve PrimaryUse no botão direito, SecondaryUse no esquerdo e Interact em E.

PlayerInputReader expõe ItemModifierAction e ItemModifierHeld. PlayerItemController consulta o estado no pressionamento primário e chama ItemHolderComponent.PrimaryPressed(bool). O item lê Holder.PrimaryModified em OnPrimaryPressed. Soltar Shift depois do disparo não muda o ping. Outros itens podem consultar o mesmo estado e implementar IModifiedPrimary para informar ModifiedPrimaryDescription ao ItemHUD. O HUD usa os bindings reais. O fluxo secundário continua independente. Veja [Sonar](Sonar.md).

Para alterar comandos em execução, use as Actions da instância do leitor. Desative a Action antes de PerformInteractiveRebinding, descarte a operação e restaure o estado da Action ao concluir ou cancelar. Use SaveBindingOverridesAsJson e LoadBindingOverridesFromJson em PlayerInputReader.Actions para exportar ou importar overrides. Não há menu nem gravação automática.

## Sprint

Segure Shift esquerdo com movimento horizontal. Em PlayerMovement, **Sprint Enabled** habilita a ação e **Sprint Speed Multiplier** vale 1,5 inicialmente. O alvo voluntário XZ recebe o fator depois dos modificadores de velocidade, inclusive ao nadar. A aceleração, a resistência e o eixo vertical continuam no integrador. ItemHolderComponent.IsUsingItem acompanha os comandos primário e secundário até a liberação ou troca de item. Com Shift mantido, a corrida volta após soltar o último comando. O modificador dos itens continua disponível no mesmo binding.
