# Deep Waters — desenvolvimento

- Prefira composição, responsabilidade única e dependências explícitas. Evite ciclos, monólitos, God Objects, Singletons desnecessários e estado global mutável.
- Separe configuração, estado por instância, execução e apresentação. Separe comandos da leitura de input. Câmera, HUD, cursor, áudio de escuta e dispositivos locais pertencem ao operador apropriado.
- Preserve múltiplos jogadores, mundos e veículos independentes. Evite um jogador global. Distinga identidade de conteúdo, instância e equipamento. Considere origem, validação, autoridade futura e encerramento das ações.
- O Sandbox compõe cenários. Sistemas reutilizáveis devem funcionar sem ele. Mantenha ferramentas em Assets/Editor e lógica de runtime independente de UnityEditor.
- Reutilize sistemas existentes. Evite duplicação, abstrações especulativas e refatorações fora do escopo. Preserve GUIDs, referências, compatibilidade dos blueprints e configuração visual.
- Documente funcionalidades e decisões arquiteturais em Docs, atualize o índice e o progresso quando aplicável. Valide em cópia isolada e diferencie testes executados de verificações pendentes.
