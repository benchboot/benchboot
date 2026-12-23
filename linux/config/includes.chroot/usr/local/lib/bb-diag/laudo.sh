# shellcheck shell=bash
# Gravação dos laudos e abertura da pasta onde eles ficam.

# As cores são só da tela: o laudo é lido depois em qualquer editor de texto.
sem_cores() { sed 's/\x1b\[[0-9;]*m//g'; }

# Mostra a entrada na tela e grava a mesma coisa, sem cores, no arquivo.
# Linha a linha, para o técnico acompanhar os testes demorados.
# Uso: comando | salvar [-a] ARQUIVO   (-a acrescenta ao que já existe)
salvar() {
  local linha limpa cor=$'\e\\[[0-9;]*m'
  if [[ "$1" == "-a" ]]; then shift; else : > "$1"; fi
  while IFS= read -r linha || [[ -n "$linha" ]]; do
    printf '%s\n' "$linha"
    limpa="$linha"
    while [[ "$limpa" =~ $cor ]]; do limpa="${limpa/"${BASH_REMATCH[0]}"/}"; done
    printf '%s\n' "$limpa" >&3
  done 3>> "$1"
}

# Abre a pasta no gerenciador de arquivos, como o usuário da área de trabalho.
# O exo-open vem com o XFCE. Se ele falhar logo de início, avisa em vez de não fazer nada.
abrir_pasta() {
  local pasta="$1" usuario="$2" pid
  sudo -u "$usuario" exo-open "$pasta" >/dev/null 2>&1 &
  pid=$!
  sleep "${ESPERA_PASTA:-2}"
  if ! kill -0 "$pid" 2>/dev/null && ! wait "$pid"; then
    echo "Não foi possível abrir a pasta. Os laudos estão em: $pasta"
    return 1
  fi
}
