# Implementatiepunten

De interfaces staan in `Application/`; de concrete klassen staan in `Implementations/`. De simulated-annealing-loop staat in `Implementations/Application/SimulatedAnnealingSolver.cs`.

- `Implementations/Infrastructure/ProblemDataLoader.cs`: orderbestand en afstandsmatrix parsen; controleer kolom-/rijvolgorde en behoud asymmetrische afstanden.
- `Implementations/Application/InitialPlanBuilder.cs`: een startplan maken met bezoekdagen en routes die aan de frequentie- en routebeperkingen voldoen.
- `Implementations/Application/ObjectiveFunction.cs`: rijtijd, servicetijd en storttijd optellen en strafkosten voor onjuiste bediening berekenen.
- `Implementations/Application/Moves/`: omkeerbare add-, remove- en relocate-moves implementeren; de factory staat in `Implementations/Application/RandomPlanMoveFactory.cs`.
- `Implementations/Infrastructure/CheckerSolutionWriter.cs`: plan serialiseren naar het exacte standaardformaat van de checker.
- `Program.cs`: invoerpaden/configuratie samenbrengen, componenten aanmaken, solver starten en uitvoer opslaan.
- `Implementations/Application/SimulatedAnnealingSolver.cs`: eventueel stoppen na langdurige stagnatie en voortgang rapporteren.

Voor data-inlezen en checkeruitvoer moet eerst het exacte bestandsformaat worden bevestigd. Een routevalidator en tests voor score, moves en randvoorwaarden zijn ook nodig voordat een gevonden plan betrouwbaar kan worden ingeleverd.

`Domain/` bevat de probleem- en oplossingsmodellen. `Application/` bevat de contracten en instellingen die de implementaties gebruiken.