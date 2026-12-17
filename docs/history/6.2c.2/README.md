# Phase 6.2c.2 validated D comparison
Source: user-provided information-results-D.csv, 246/246 tests reported. 224 fights, 14 configurations x 8 actual world seeds 50–57 x 2 search seeds 0–1. 215 victories, 9 defeats; no missing coverage or budget stops. Means below computed from raw rows; search ms per decision = summed SearchMs / summed Searches, not per-fight average. Not a BDN report.

| Budget | Mode | Worlds x iterations | Wins / 16 | Mean fitness | Mean HP | ms/decision |
|---:|---|---|---:|---:|---:|---:|
| 6000 | WorldMean | 15x400 | 16 | .293750 | 23.50 | 57.35 |
| 6000 | WorldMean | 60x100 | 12 | -.064844 | 14.81 | 51.10 |
| 6000 | WorldMean | 300x20 | 15 | .185938 | 19.88 | 55.79 |
| 6000 | Visits | 8x750 | 15 | .202344 | 21.19 | 55.22 |
| 6000 | InformationVisits | 1x6000 | 15 | .150000 | 17.00 | 212.86 |
| 6000 | InformationMean | 1x6000 | 14 | .080469 | 16.44 | 211.10 |
| 6000 | PerfectVisits | 1x6000 | 16 | .287500 | 23.00 | 57.33 |
| 6000 | PerfectIncumbent | 1x6000 | 16 | .359375 | 28.75 | 53.55 |
| 30000 | WorldMean | 5x6000 | 16 | .306250 | 24.50 | 289.82 |
| 30000 | Visits | 60x500 | 16 | .287500 | 23.00 | 281.40 |
| 30000 | InformationVisits | 1x30000 | 16 | .288281 | 23.06 | 1168.39 |
| 30000 | InformationMean | 1x30000 | 16 | .288281 | 23.06 | 1167.60 |
| 30000 | PerfectVisits | 1x30000 | 16 | .300781 | 24.06 | 287.01 |
| 30000 | PerfectIncumbent | 1x30000 | 16 | .400781 | 32.06 | 284.40 |

Perfect modes privileged, not fair live-game policies or proven optima. Information modes share equal fitness on all 16 30k pairs. WorldMean 15x400 is provisional practical reference: combined with prior seeds 42–49, 32/32 wins. ISMCTS improves substantially at 30k, but runtime at equal nominal iterations is higher. Neither the shape of the quality curve nor causal source of runtime gap established by the measurements. Diagnose before optimization (6.2c.3).
