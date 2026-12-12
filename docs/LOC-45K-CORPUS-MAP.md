# Library of Congress HABS/HAER/HALS Corpus Map & Architectural Uniqueness Index

> Generated UTC `2026-12-12T10:34:14Z` · Source DB `data/loc-master.db` · Pure `.NET 10` Sparse TF-IDF (`V=4,096`) + Spherical K-Means++ (`K=80`, seed `42`, `10` iters, `24` CPU threads)

## 1. Corpus Totals & Compute Telemetry

| Metric | Value |
| --- | ---: |
| **Total Items Indexed** | **45,082** |
| **Measured Drawings** | **10,395** (23.1%) · **10,195** structures · **70,469** total sheets |
| **States / Territories Covered** | **53** |
| **Architectural Clusters (`K`)** | **80** (80 with measured drawings) |
| **Stratified Diversity Breadth** | Top 30 covers **30** clusters · Top 500 covers **80/80** measured-structure clusters |
| **Elapsed CPU / Wall Time** | **869 ms** (**0.0193 ms/item**) — load `104ms`, tfidf `273ms`, kmeans `126ms`, rank `124ms`, sqlite `217ms` |

### Collection Split (HABS / HAER / HALS)

| Collection | Items | Share | Measured | Measured Sheets |
| --- | ---: | ---: | ---: | ---: |
| **HABS** | 45,062 | 100.0% | 10,390 | 70,465 |
| **HAER** | 11 | 0.0% | 4 | 0 |
| **HALS** | 9 | 0.0% | 1 | 4 |

### Refined Tier Distribution

| Tier | Criteria | Items | Share |
| --- | --- | ---: | ---: |
| **Tier A** | Measured structure (`uniqueness >= 0.42` or `sheets >= 4` or non-standard archetype) | 9,052 | 20.1% |
| **Tier B** | Standard measured structure | 1,143 | 2.5% |
| **Tier C** | Unique photo-only landmark (`uniqueness >= 0.48`) | 1,091 | 2.4% |
| **Tier D** | Common photo-only or non-structure record | 33,796 | 75.0% |

## 2. Top 25 Architectural Archetype Clusters

| Cluster | Label | Total | Measured | Mean Uniqueness | Exemplar Landmark |
| ---: | --- | ---: | ---: | ---: | --- |
| #0 | Houses · William · Timber | 7,025 | 1,933 | 0.2640 | `ma0158` Derby House, 168 Derby Street, Salem, Essex County, MA |
| #1 | Domes · Houses · Domestic Life | 2,561 | 705 | 0.2949 | `tn0094` Ramsey House, Thorngrove Pike, Knoxville, Knox County, TN |
| #2 | Grand Estates · Hotels · Taverns (Inns) | 1,703 | 508 | 0.4103 | `la0231` Riverlake Plantation, Oscar, Pointe Coupee Parish, LA |
| #3 | Churches · Episcopal · Presbyterian | 1,661 | 491 | 0.3090 | `ny0934` Church of the Ascension, Fifth Avenue & Tenth Street, New York Coun… |
| #4 | Forts & Fortifications · Arsenal · Mccoy | 1,498 | 366 | 0.3069 | `ny0917` Fort Rensselaer, Canajoharie, Montgomery County, NY |
| #5 | Civil Works · Canal · Dam | 1,442 | 264 | 0.3271 | `tx0543` Main Street, 400-700 Blocks (Commercial Buildings), Calvert, Robert… |
| #6 | Barns · Agriculture · Stone Buildings | 1,113 | 321 | 0.2610 | `ny1717` Kykuit, Coach Barn, 200 Lake Road, Pocantico Hills, Westchester Cou… |
| #7 | Bridges · Vehicular · Houses | 1,076 | 167 | 0.2382 | `ny0765` Sayrelands, Montauk Highway, Bridgehampton, Suffolk County, NY |
| #8 | Transportation · Vehicular Bridges · Concrete | 964 | 204 | 0.3001 | `in0218` Bells Ford Bridge, Spanning East Fork White River at State Route 25… |
| #9 | Civic Halls · Historic House Museums · Libraries | 822 | 320 | 0.3494 | `oh0263` James Whallon House, 11000 Winton Road, Greenhills, Hamilton County… |
| #10 | Commercial Facilities · Commerce · Civil Works | 758 | 106 | 0.2831 | `il0040` Republic Building, 209 South State Street, Chicago, Cook County, IL |
| #11 | Stores & Shops · Offices · Commerce | 750 | 163 | 0.3774 | `nh0146` Simeon Folsom House & Stores, Pleasant & High Streets, Exeter, Rock… |
| #12 | Naval Yards & Naval Stations · Harbor · Base | 713 | 25 | 0.3328 | `fl0050` U.S. Naval Air Station, Commandant's Quarters, Pensacola, Escambia … |
| #13 | Company · Factories · Manufacturing | 685 | 75 | 0.3916 | `dc0260` Washington Loan & Trust Company, West End Branch, Seventeenth & G S… |
| #14 | Farmhouses · Farm · Agriculture | 680 | 214 | 0.3626 | `nj0850` Brandt-Headley Farm House, 1827 Vauxhall Road, Union, Union County,… |
| #15 | Air · Base · Force | 625 | 29 | 0.3139 | `oh1653` Wright-Patterson Air Force Base, Area B, Building No. 12, Technical… |
| #16 | Railroad Bridges · Transportation · Railway | 616 | 80 | 0.3421 | `la0507` Huey P. Long Bridge, Spanning Mississippi River approximately midwa… |
| #17 | Steel Truss Bridges · Transportation · Civil Engineering | 593 | 54 | 0.2698 | `md1305` Waverly Street Bridge, Spanning George's Creek, Westernport, MD, We… |
| #18 | Railroad Depots · Station · Transportation | 576 | 97 | 0.3142 | `ca2187` National City Depot, 900 West Twenty-third Street, National City, S… |
| #19 | Outbuildings · Smokehouses · Houses | 572 | 171 | 0.3600 | `va0384` Wales, U.S. Route 460 vicinity, Petersburg, Petersburg, VA |
| #20 | Log Cabins · Lodge · Houses | 560 | 145 | 0.2504 | `fl0032` Whiddon Log Cabin, U.S. Route 98, Hampton Springs, Taylor County, FL |
| #21 | Military Facilities · Ordnance Industry · Cold War | 544 | 33 | 0.3558 | `pr0070` Quarters No. 211, Boulevard Norzagaray, San Juan, San Juan Municipi… |
| #22 | Schools · Education · Academy | 538 | 146 | 0.3245 | `ct0192` Bullet Hill School, U.S. Routes 6 & 202, Southbury, New Haven Count… |
| #23 | Officers' Quarters · Forts & Fortifications · Military Headquarters | 525 | 100 | 0.2925 | `wy0005` Officer's Quarters "F", Fort Laramie, Goshen County, WY |
| #24 | Parks · Recreation · Trees | 512 | 117 | 0.4409 | `la0499` Audubon Park, Saint Charles Avenue, New Orleans, Orleans Parish, LA |

## 3. Top 30 Highest-Priority Unique Measured Landmarks

| Rank | ID | Survey | Title | State | Sheets | Uniqueness | Cluster |
| ---: | --- | --- | --- | --- | ---: | ---: | --- |
| 1 | `dc0776` | HABS DC0776 | L'Enfant-McMillan Plan of Washington, DC, Washington, Distr… | District of Columbia | 32 | 0.7200 | #54 Friends Meeting Houses · Privies · … |
| 2 | `pa0654` | HABS PA0654 | Tannery, Monocacy Creek vicinity, Bethlehem, Northampton Co… | Pennsylvania | 16 | 0.7171 | #48 Missions · Adobe Buildings · Ruins |
| 3 | `il0752` | HABS IL0752 | Center & Chestnut Streets, Le Roy, McLean County, IL | Illinois | 16 | 0.7114 | #16 Railroad Bridges · Transportation ·… |
| 4 | `ca4333` | HABS CA4333 | Parker Center, 150 North Los Angeles Street Los Angeles Civ… | California | 30 | 0.7112 | #73 Law Offices · Governors · Green |
| 5 | `wv0160` | HABS WV0160 | William Richards Building, Shenandoah Street, Harpers Ferry… | West Virginia | 13 | 0.7173 | #76 Smith · Houses · William |
| 6 | `nj0313` | HABS NJ0313 | Riverside, West Delaware Street, Burlington, Burlington Cou… | New Jersey | 45 | 0.7073 | #59 Catholic Churches · Roman · Religio… |
| 7 | `ny0656` | HABS NY0656 | Boscobel, State Route 9D, Garrison, Putnam County, NY | New York | 28 | 0.7011 | #2 Grand Estates · Hotels · Taverns (I… |
| 8 | `hi0040` | HABS HI0040 | Ali'Iolani Hale, 463 South King Street, Honolulu, Honolulu … | Hawaii | 12 | 0.7093 | #55 Housing · Officers' Quarters · Domes |
| 9 | `pa0508` | HABS PA0508 | The Cloisters, Ephrata, Lancaster County, PA | Pennsylvania | 61 | 0.6973 | #63 Tower · Water · Cloister |
| 10 | `nj1777` | HABS NJ1777 | Whitesbog Village & Cranberry Bog, Whitesbog Road, Pemberto… | New Jersey | 13 | 0.7002 | #24 Parks · Recreation · Trees |
| 11 | `pa0668` | HABS PA0668 | U.S. Naval Asylum, Biddle Hall, Gray's Ferry Avenue, Philad… | Pennsylvania | 30 | 0.6920 | #66 Gate · Society · Entrance |
| 12 | `nj0857` | HABS NJ0857 | Reverend Jacob R. Castner Parsonage, Main Street, Asbury, W… | New Jersey | 26 | 0.6898 | #64 Methodist · Churches · Episcopal |
| 13 | `vt0131` | HABS VT0131 | Marsh-Billings-Rockefeller National Historical Park, 54 Elm… | Vermont | 19 | 0.6880 | #69 Park · Tobacco Barns · Exhibition B… |
| 14 | `ky0089` | HABS KY0089 | Whitehall, Clay Lane, Richmond, Madison County, KY | Kentucky | 12 | 0.6967 | #19 Outbuildings · Smokehouses · Houses |
| 15 | `ny2019` | HABS NY2019 | Trans World Airlines Flight Center, John F. Kennedy Interna… | New York | 32 | 0.6847 | #65 Hangars · National Space Program · … |
| 16 | `ma0417` | HABS MA0417 | Star of the Sea Youth Hostel, Western Avenue, Nantucket, Na… | Massachusetts | 11 | 0.6931 | #39 Bridges · Transportation · Concrete… |
| 17 | `il1012` | HABS IL1012 | Beecher Mausoleum, Route 1 and Horner Lane, Beecher, Will C… | Illinois | 14 | 0.6803 | #61 Cemeteries · Tombs & Sepulchral Mon… |
| 18 | `mo0252` | HABS MO0252 | Oakland, 7801 Genesta Street, Affton, St. Louis County, MO | Missouri | 12 | 0.6846 | #18 Railroad Depots · Station · Transpo… |
| 19 | `tx0520` | HABS TX0520 | Schmid Brothers Building, Commerce & Park Streets, Brenham,… | Texas | 11 | 0.6887 | #75 Storefronts · Commercial Facilities… |
| 20 | `ca0740` | HABS CA0740 | U.S. Branch Mint, Mission & Fifth Streets, San Francisco, S… | California | 23 | 0.6730 | #41 Mining · Mine · Ruins |
| 21 | `ct0105` | HABS CT0105 | Andrews Homestead, Route 6A West, Meriden, New Haven County… | Connecticut | 10 | 0.6915 | #60 Masonic Buildings · Fraternal Lodge… |
| 22 | `az0678` | HABS AZ0678 | Taliesin West, Drafting Studio, 12621 North Frank Lloyd Wri… | Arizona | 12 | 0.6786 | #37 Wood Structural Frames · Clapboard … |
| 23 | `in0250` | HABS IN0250 | Knightstown Academy, Carey Street, Knightstown, Henry Count… | Indiana | 12 | 0.6777 | #58 National Cemeteries · Stages (Platf… |
| 24 | `mo0432` | HABS MO0432 | New York Life Insurance Building, 20 West Ninth Street, Kan… | Missouri | 20 | 0.6655 | #11 Stores & Shops · Offices · Commerce |
| 25 | `la0274` | HABS LA0274 | Avery Island Salt Works, Akzo Salt Incorporated, Avery Isla… | Louisiana | 20 | 0.6654 | #33 Plant · Steel Industry · Works |
| 26 | `pr0095` | HABS PR0095 | Casa Blanca, San Sebastian Street (West End), San Juan, San… | Puerto Rico | 17 | 0.6648 | #67 San · Francisco · Neighborhood |
| 27 | `ky0035` | HABS KY0035 | Piatt's Landing, Upper East Bend Bottoms, Burlington, Boone… | Kentucky | 11 | 0.6783 | #34 Maritime · Boats · Fishing Vessels |
| 28 | `il0766` | HABS IL0766 | Public Square, Bloomington, McLean County, IL | Illinois | 12 | 0.6722 | #56 Courthouses · Jails · Capitols |
| 29 | `dc0934` | HABS DC0934 | Vietnam Veterans Memorial, West Potomac Park, Washington, D… | District of Columbia | 21 | 0.6585 | #62 Monuments & Memorials · Commemorati… |
| 30 | `tx0734` | HABS TX0734 | No. 61 Dallas Street, Jefferson, Marion County, TX | Texas | 10 | 0.6783 | #12 Naval Yards & Naval Stations · Harb… |
