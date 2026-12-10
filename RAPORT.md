# 1. Intrebarea

10. Ce prag de scor separa intrebarile cu si fara raspuns?

# 2. Rezultatele

| Configuratia | Rezultate |
| --- | --- |
| C1 | Prag 0,50. TP=26, FP=3, FN=4, TN=7. Precizie=89,66%, recall=86,67%, F1=88,14%. |
| C2 | Prag 0,55. TP=23, FP=1, FN=7, TN=9. Precizie=95,83%, recall=76,67%, F1=85,19%. |
| C3 | Prag 0,60. TP=15, FP=0, FN=15, TN=10. Precizie=100%, recall=50%, F1=66,67%. |

TP = raspuns corect. FP = raspuns dat fara suport.
FN = refuz gresit. TN = refuz corect.

# 3. Concluzia si implementarea

Am ales pragul 0,50. Dintre cele trei valori testate,
acesta a dat cel mai bun F1.

Pragul se aplica in endpointul `GET /api/ask?q=...`,
definit in `Biblioteca/Rag/RegulationAsk.cs`.
Valoarea este setata in `Biblioteca/appsettings.json`,
la `Rag:AskThreshold`.
# 4. Folosirea AI

* Instrumente folosite: ChatGPT si `embeddinggemma`.
* La ce pasi: ChatGPT m-a ajutat la implementarea
  si depanarea endpointului `/api/ask`, la organizarea
  experimentului si la redactarea raportului.
  Am verificat manual endpointul cu intrebari cu
  si fara raspuns. Aplicatia foloseste `embeddinggemma`
  pentru cautare si calcularea scorurilor.
