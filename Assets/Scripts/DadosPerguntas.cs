using System;

// Estrutura de dados que espelha o perguntas.json gerado a partir de Perguntas.xlsx.
// Cada alternativa carrega uma intensidade (0-3) para os QUATRO perfis simultaneamente.
// Não existe pontuação mínima: o usuário percorre todas as fases em sequência.

[Serializable]
public class Alternativa
{
    public string texto;
    public int assertivo;
    public int passivo;
    public int rigido;
    public int prolixo;
}

[Serializable]
public class Pergunta
{
    public int id;
    public string textoNPC;
    public Alternativa[] alternativas; // 4 itens
}

[Serializable]
public class Fase
{
    public int numero;
    public string nome;
    public Pergunta[] perguntas;
}

[Serializable]
public class BancoDePerguntas
{
    public Fase[] fases;
}
