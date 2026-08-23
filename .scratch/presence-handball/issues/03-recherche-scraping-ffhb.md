Type: research
Status: claimed

## Question

Étudier les pages FFHB de Betschdorf SM1 et SM2 pour évaluer la faisabilité du scraping des matchs à venir :

- [SM1](https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-02-2e-division-territoriale-masculins-32548/)
- [SM2](https://www.ffhandball.fr/competitions/saison-2026-2027-22/departemental/67-04-4e-division-territoriale-masculins-32568/)

À déterminer :
- La structure HTML/DOM exploitable pour extraire les matchs à venir de l'équipe (date, heure, adversaire, lieu domicile/extérieur), et si un rendu JS côté client est nécessaire (SPA) ou si le HTML est directement exploitable côté serveur.
- La présence d'un `robots.txt` et de CGU limitant ou encadrant le scraping de ce site, et toute API publique/officielle FFHB alternative qui éviterait le scraping.
- La fréquence à laquelle les données de la page changent (report de match, changement d'horaire).
- Une **clé d'identité stable** pour un match donné à travers des scrapes successifs, permettant de détecter une mise à jour (ex. heure modifiée) plutôt que de créer un doublon.
