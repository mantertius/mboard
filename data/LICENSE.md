# Licença dos dicionários

`pt-BR.tsv` e `en.tsv` são derivados das listas de frequência de palavras do projeto
[FrequencyWords](https://github.com/hermitdave/FrequencyWords), de Hermit Dave, geradas a
partir do corpus OpenSubtitles 2018 (arquivos `content/2018/pt_br/pt_br_full.txt` e
`content/2018/en/en_full.txt`, limitados às 120 mil palavras mais frequentes de cada idioma).

O conteúdo dessas listas é licenciado sob
[CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/). Os arquivos desta pasta
são obra derivada e seguem a mesma licença.

Alterações feitas por `tools/build_lexicon.py`:

- mantidas só palavras com letras (português com acentos e ç; inglês só a-z);
- removidas letras soltas que não são palavras;
- em português, removida a forma sem acento quando a acentuada é pelo menos 20 vezes mais
  comum ("nao", "voce");
- em inglês, os pedaços de contração que o corpus separa ("don", "t") viraram contrações
  inteiras ("don't"), com frequência estimada, e "i" virou "I".

O código deste repositório continua sob a licença MIT (arquivo `LICENSE` na raiz).
