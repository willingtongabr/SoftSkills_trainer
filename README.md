# SoftSkills Trainer – Simulador de entrevista de emprego em Realidade Virtual

Protótipo desenvolvido como Trabalho de Conclusão de Curso (Bacharelado em Ciência da Computação – Universidade de Marília, 2026):

> **Realidade Virtual no Treinamento Comportamental: Um Protótipo em Unity para Simulação de Processos Seletivos**
> Autor: Willington Gabriel de Andrade · Orientador: Prof. Ms. Henrique Leal Tavares

O usuário participa de uma entrevista simulada com um entrevistador virtual (NPC) em uma sala corporativa, usando um smartphone Android acoplado a um headset VR Box (Google Cardboard). As respostas são escolhidas pela direção da cabeça (*head-gaze*), mantendo o olhar sobre a alternativa por 3 segundos. Ao final, o sistema mostra uma pontuação global e a distribuição das respostas em quatro perfis comportamentais: **assertivo, passivo, rígido e prolixo**.

## Banco de perguntas

- [`Assets/Data/perguntas.json`](Assets/Data/perguntas.json) – banco usado pelo protótipo: 100 perguntas em 6 fases, com 4 alternativas cada e os pesos de cada perfil.
- [`Perguntas.xlsx`](Perguntas.xlsx) – o mesmo banco em planilha, para leitura.

| Fase | Tema | Perguntas no banco | Sorteadas por sessão |
|---|---|---|---|
| 1 | Recepção e Boas-Vindas | 15 | 1 |
| 2 | Comunicação e Relacionamento Interpessoal | 20 | 3 |
| 3 | Trabalho em Equipe e Resolução de Conflitos | 20 | 3 |
| 4 | Dinâmicas Situacionais e Resolução de Problemas | 20 | 3 |
| 5 | Autoconhecimento e Inteligência Emocional | 15 | 3 |
| 6 | Encerramento e Considerações Finais | 10 | 1 |

## Scripts principais (`Assets/Scripts`)

| Script | Função |
|---|---|
| `DialogueManager.cs` | Carrega o JSON, sorteia as perguntas de cada fase (Fisher-Yates) e controla a entrevista |
| `ScoreManager.cs` | Soma os pesos dos perfis e mostra a pontuação na tela final |
| `DadosPerguntas.cs` | Classes que mapeiam o JSON |
| `GazeButton.cs` | Seleção por olhar com tempo de permanência de 3 s |
| `NPCVoiceController.cs` | Áudio das perguntas (com TTS do Android como alternativa) e animação de fala do NPC |
| `NPCHeadLookAt.cs` | Faz o NPC olhar para o candidato |
| `VrModeController.cs` / `CardboardStartup.cs` | Modo VR do Cardboard e configuração do visualizador |
| `MonitorDesempenho.cs` | Registra FPS, tempo de quadro, draw calls e triângulos |

## Requisitos

- **Unity 6000.3.16f1** (URP)
- Módulo **Android Build Support**
- [Google Cardboard XR Plugin](https://github.com/googlevr/cardboard-xr-plugin) – já referenciado em `Packages/manifest.json`
- Smartphone Android 8.0 (API 26) ou superior, com giroscópio, e um visualizador VR Box / Cardboard

## Pacotes da Asset Store (não incluídos)

Os modelos 3D de terceiros **não estão neste repositório**, porque a licença da Unity Asset Store não permite redistribuí-los. Para abrir o projeto completo, importe pela Asset Store (Window → Package Manager → My Assets):

| Pacote | Autor | Pasta esperada |
|---|---|---|
| POLYGON Generic | Synty Studios | `Assets/Synty/PolygonGeneric` |
| POLYGON Starter | Synty Studios | `Assets/Synty/PolygonStarter` |
| Office Essentials Pack | nappin | `Assets/nappin/OfficeEssentialsPack` |
| Human Character Dummy | Kevin Iglesias | `Assets/Kevin Iglesias/Human Character Dummy` |

Sem esses pacotes o projeto abre normalmente, mas a cena `Assets/Scenes/SampleScene.unity` aparece sem o cenário (objetos rosa ou ausentes).

## Como executar

1. Clone o repositório e importe os pacotes acima.
2. Abra a pasta no Unity Hub com a versão 6000.3.16f1.
3. Abra `Assets/Scenes/SampleScene.unity`.
4. Para testar no editor, aperte Play e use o mouse para girar a câmera (`EditorCameraLook.cs`).
5. Para o celular: File → Build Profiles → Android → Build, instale o APK e encaixe o aparelho no VR Box.
