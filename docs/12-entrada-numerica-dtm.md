# Entrada decimal nas telas dos DTMs

## Problema reproduzido

No LD301 DTM 3.03 instalado, com as configurações regionais pt-BR do Windows,
o campo de damping é apresentado como `0,00`. A entrada `1,5` resulta no comando
HART 34 com `3FC00000` (1.5), mas a entrada `2.5` era interpretada como **25**:
comando 34 com `41C80000`, confirmado pela leitura do comando 15.
O DTM trata o ponto como separador de milhares. Dependendo do valor e dos limites
do parâmetro, isso pode causar alteração incorreta ou rejeição da escrita.

Esse caso foi reproduzido localmente. Ainda é necessário confirmar em uma estação
dos alunos se ele explica integralmente o relato de nenhuma escrita numérica.
O idioma do VS Code não participa da conversão feita pelo controle ActiveX.

## Correção

O host adapta ponto e vírgula ao separador já exibido nos campos decimais dos
controles nativos Edit/ThunderRT6TextBox hospedados no DTM. Isso acontece antes
da validação do fabricante, sem mudar as configurações regionais do Windows,
o idioma da interface, as políticas de escrita ou os bytes do protocolo.

O reconhecimento exige um valor decimal formatado no campo. Campos de texto
com letras, inteiros sem separador, senhas, campos somente leitura e caixas de
seleção não recebem esse tratamento. O mecanismo não é um editor universal de
parâmetros: outros tipos de controle de terceiros precisam de validação própria.
Colagens numéricas aceitam um único ponto ou vírgula; entradas com separadores
misturados ou repetidos são recusadas e mantêm o conteúdo anterior.

O tratamento acompanha as páginas criadas dinamicamente pelo DTM e é removido
ao destruir a tela. Não exige executar o LasecFDT ou VS Code como administrador.

## Validação

- Antes: `2.5` -> comando 34 `41C80000` -> leitura 15 confirma 25.
- Depois, no mesmo DTM e ambiente: `2.5` -> campo `2,5` -> comando 34
  `40200000` -> leitura 15 confirma 2.5.
- Testes de regressão para controles Edit nativos com os dois separadores,
  conversão de colagens pt-BR/en-US, recusa de entradas ambíguas e escrita/leitura
  do instrumento de teste. O workflow de Release executa esses testes.

Para diagnóstico isolado em telas pequenas, o TestHost aceita `--scroll-ui`.
O instrumento de teste passou a responder aos comandos 14, 15, 34 e 35.

## Conferência na estação dos alunos

Atualizar o **LasecFDT** e reabrir o aplicativo. Conectar com política Full
autorizada, alterar o damping com `1.5` e com `2,5`, acionar **Write** e abrir
novamente a página. No log de comunicação, verificar o comando 34 e a resposta
do comando 15. Ausência de comando de escrita, recusa por política e retorno de
erro do instrumento são situações diferentes de erro de separador decimal.
Salvar o projeto do simulador continua sendo necessário para persistir suas
alterações no arquivo `.lsproj`.
