# Segurança

O Finny trabalha com dados bancários. A primeira entrega é local. A spec de login protege as rotas privadas com sessão da conta ADM. Na etapa compartilhada, o servidor valida as permissões de leitura e edição concedidas pela conta ADM por responsável.

Mantenha as credenciais da Pluggy no `.env` local, com acesso exclusivo do servidor. Use dados fictícios ou mascarados em testes e documentos. Trate arquivos de banco e backups como extratos bancários.

Se houver exposição de uma credencial, revogue ou gire a credencial no provedor e atualize a configuração local.
