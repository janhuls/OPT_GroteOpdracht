# Buurbewegingen

Concrete implementaties van `IPlanMove` staan in deze map. Iedere move past een kleine wijziging toe en moet deze met `Undo` exact kunnen herstellen.

- `InsertAddressMove`: voegt een adres aan een route toe en past de set overgeslagen adressen aan.
- `RemoveAddressMove`: verwijdert een routebezoek en past de set overgeslagen adressen aan.
- `RelocateAddressMove`: verplaatst een bezoek binnen of tussen routes.
- Later kunnen moves worden toegevoegd voor het wisselen van dag/truck of het aanpassen van bezoekpatronen.

Controleer bij verdere implementatie ook bezoekpatronen, capaciteit en maximale werktijd. De exacte omgang met tussentijdse stortingen en niet-toegestane plannen moet aansluiten op de opdrachtchecker.