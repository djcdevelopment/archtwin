# Library of Congress HABS/HAER/HALS Corpus Map & Architectural Uniqueness Index

> Generated UTC `2026-12-12T08:09:26Z` · Source DB `/home/derek/work/archtwin/data/loc-master.db` · Pure `.NET 10` Sparse TF-IDF (`V=1,214`) + Spherical K-Means++ (`K=40`, seed `42`, `10` iters, `24` CPU threads)

## 1. Corpus Totals & Compute Telemetry

| Metric | Value |
| --- | ---: |
| **Total Items Indexed** | **2,100** |
| **Measured Drawings** | **465** (22.1%) · **462** structures · **2,499** total sheets |
| **States / Territories Covered** | **7** |
| **Architectural Clusters (`K`)** | **40** (38 with measured drawings) |
| **Stratified Diversity Breadth** | Top 30 covers **30** clusters · Top 462 covers **38/38** measured-structure clusters |
| **Elapsed CPU / Wall Time** | **142 ms** (**0.0676 ms/item**) — load `6ms`, tfidf `48ms`, kmeans `24ms`, rank `13ms`, sqlite `26ms` |

### Collection Split (HABS / HAER / HALS)

| Collection | Items | Share | Measured | Measured Sheets |
| --- | ---: | ---: | ---: | ---: |
| **HABS** | 2,100 | 100.0% | 465 | 2,499 |
| **HAER** | 0 | 0.0% | 0 | 0 |
| **HALS** | 0 | 0.0% | 0 | 0 |

### Refined Tier Distribution

| Tier | Criteria | Items | Share |
| --- | --- | ---: | ---: |
| **Tier A** | Measured structure (`uniqueness >= 0.42` or `sheets >= 4` or non-standard archetype) | 443 | 21.1% |
| **Tier B** | Standard measured structure | 19 | 0.9% |
| **Tier C** | Unique photo-only landmark (`uniqueness >= 0.48`) | 181 | 8.6% |
| **Tier D** | Common photo-only or non-structure record | 1,457 | 69.4% |

## 2. Top 25 Architectural Archetype Clusters

| Cluster | Label | Total | Measured | Mean Uniqueness | Exemplar Landmark |
| ---: | --- | ---: | ---: | ---: | --- |
| #0 | Houses · Adobe Buildings · Greek Revival | 362 | 31 | 0.2449 | `al0904` McNamee-Torbert House, 410 Geneva Street, Opelika, Lee County, AL |
| #1 | Domes · Houses · Domestic Life | 129 | 39 | 0.3523 | `ar1151` Durst House, 857 Fairview Drive, Fayetteville, Washington County, AR |
| #2 | Forts & Fortifications · Arsenals · Naval | 107 | 48 | 0.3829 | `ak0047` Naval Operating Base Dutch Harbor & Fort Mears, Unalaska, Aleutian … |
| #3 | Commercial Facilities · Commerce · Water | 101 | 9 | 0.2858 | `al0503` 50-52 North Commercial Street (Commercial Building), Mobile, Mobile… |
| #4 | Ranches · Dirt Roads · Santa | 92 | 4 | 0.3327 | `az0491` William B. Back Ranch, 5525 Beaver Creek Road, Rimrock, Yavapai Cou… |
| #5 | Multiple Dwellings · Public Housing · Easter | 79 | 5 | 0.3443 | `ak0045` Town of Dyea, Skagway, Municipality of Skagway Borough, AK |
| #6 | Log Cabins · Lodge · Canyon | 75 | 42 | 0.3242 | `ak0435` Ptarmigan Creek Cabin, North bank of Ptarmigan Creek, Delta Junctio… |
| #7 | Orthodox Churches · Iconostasis · Religions | 74 | 12 | 0.2559 | `ak0258` Saints Peter & Paul Russian Orthodox Church, Church Street, Saint P… |
| #8 | Churches · Baptist · Presbyterian | 59 | 19 | 0.3622 | `al0966` Sixteenth Street Baptist Church, 1530 Sixth Avenue North, Birmingha… |
| #9 | Civic Halls · Galleries & Museums · Libraries | 58 | 23 | 0.4457 | `al1319` Auburn University, Langdon Hall, College Street, Auburn, Lee County… |
| #10 | Military Organizations · Cold War · Forts & Fortifications | 57 | 1 | 0.3567 | `ak0613` Fort St. Michael Armory, Eastern end of the old St. Michael airstri… |
| #11 | Outbuildings · Houses · Wells | 54 | 5 | 0.3299 | `al0435` Waring House, 351 Government Street, Mobile, Mobile County, AL |
| #12 | Hotels · General Stores · Post Offices | 52 | 15 | 0.4340 | `ca3305` Hotel San Diego, 301-385 West Broadway, between State & Union Stree… |
| #13 | City & Town Halls · Streamline Moderne · Masonic Buildings | 52 | 7 | 0.4362 | `al1036` Smith Hall, Capstone Drive at Sixth Avenue, Tuscaloosa, Tuscaloosa … |
| #14 | Naval Yards & Naval Stations · Military Training · Maritime | 51 | 2 | 0.4091 | `ak0268` City of Saint Paul, Saint Paul, Aleutians West Census Area, AK |
| #15 | Courthouses · Brick Buildings · Industrial Mills | 47 | 15 | 0.4307 | `al0069` Cleburne County Courthouse, U.S. Route 78, Edwardsville, Cleburne C… |
| #16 | Schools · Education · Indian | 45 | 13 | 0.4366 | `ak0432` Bureau of Indian Affairs School, Tundra Street, Bethel, Bethel Cens… |
| #17 | Astronomy · Law Offices · Observatories | 42 | 16 | 0.4943 | `az0372` Lowell Observatory, Slipher Building, 1400 West Mars Road, Flagstaf… |
| #18 | Civil Works · Log Buildings · Houses | 42 | 15 | 0.4061 | `al0500` Madame LeVert House & Office, 151 & 153 Government Street, Mobile, … |
| #19 | Storage · Garages · Ammunition Industry | 41 | 19 | 0.4601 | `ak0545` Frye-Bruhn Cold Storage Building, Alley off east side of Broadway b… |
| #20 | Ruins · Taverns (Inns) · Cliff Dwellings | 41 | 12 | 0.4601 | `az0258` Montezuma Castle, Off I-17, Camp Verde, Yavapai County, AZ |
| #21 | Hangars · Base · Aircraft | 41 | 1 | 0.3784 | `al1172` Maxwell Air Force Base, Building No. 690, 255 East Ash Street, Mont… |
| #22 | Officers' Quarters · Military Headquarters · Camp | 38 | 15 | 0.4409 | `ca3246` Camp Reynolds, Officer's Quarters, Angel Island State Park, Angel I… |
| #23 | Bathhouses · Bathing · Gold Mining | 36 | 15 | 0.4468 | `ar0034` Bathhouse Row, Maurice Bathhouse, Central Avenue, Hot Springs, Garl… |
| #24 | Apartments · Adobe Buildings · Row Houses | 34 | 4 | 0.4102 | `az0119` 447-451 South Main Avenue (House), Tucson, Pima County, AZ |

## 3. Top 30 Highest-Priority Unique Measured Landmarks

| Rank | ID | Survey | Title | State | Sheets | Uniqueness | Cluster |
| ---: | --- | --- | --- | --- | ---: | ---: | --- |
| 1 | `ak0556` | HABS AK0556 | YMCA Gymnasium, 475 State Street, Skagway, Municipality of … | Alaska | 26 | 0.7902 | #30 Nurseries (Horticulture) · Greenhou… |
| 2 | `az0067` | HABS AZ0067 | Barrio Libre, West Kennedy & West Seventeenth Streets, Meye… | Arizona | 28 | 0.7172 | #24 Apartments · Adobe Buildings · Row … |
| 3 | `ar0123` | HABS AR0123 | Lewis Brothers' Building, 1 South Bank, Fayetteville, Washi… | Arkansas | 12 | 0.7279 | #15 Courthouses · Brick Buildings · Ind… |
| 4 | `ak0339` | HABS AK0339 | Russian-American Company, Building No. 29, 202-206 Lincoln … | Alaska | 12 | 0.7217 | #23 Bathhouses · Bathing · Gold Mining |
| 5 | `ar0049` | HABS AR0049 | Johnson Mill, Johnson Road, Johnson, Washington County, AR | Arkansas | 10 | 0.7281 | #16 Schools · Education · Indian |
| 6 | `al0965` | HABS AL0965 | Rickwood Field, 1137 Second Avenue West, Birmingham, Jeffer… | Alabama | 22 | 0.6902 | #13 City & Town Halls · Streamline Mode… |
| 7 | `al0426` | HABS AL0426 | Southern Market & Municipal Building, 107-115 South Royal S… | Alabama | 16 | 0.6722 | #19 Storage · Garages · Ammunition Indu… |
| 8 | `al0755` | HABS AL0755 | East Alabama Masonic Female Institute, 205 East South Stree… | Alabama | 13 | 0.6776 | #22 Officers' Quarters · Military Headq… |
| 9 | `az0292` | HABS AZ0292 | Painted Desert Inn, Navajo, Apache County, AZ | Arizona | 12 | 0.6626 | #17 Astronomy · Law Offices · Observato… |
| 10 | `ar1156` | HABS AR1156 | Deepwood House, 4697 West Finger Road, Fayetteville, Washin… | Arkansas | 19 | 0.6381 | #18 Civil Works · Log Buildings · Houses |
| 11 | `az0258` | HABS AZ0258 | Montezuma Castle, Off I-17, Camp Verde, Yavapai County, AZ | Arizona | 20 | 0.6367 | #20 Ruins · Taverns (Inns) · Cliff Dwel… |
| 12 | `al1383` | HABS AL1383 | Louisville & Nashville Railroad Depot, 4 Martin Luther King… | Alabama | 22 | 0.6280 | #35 Victorian Turret · Road & Roadside … |
| 13 | `az0047` | HABS AZ0047 | Pipe Spring Fort, Moccasin, Mohave County, AZ | Arizona | 15 | 0.6279 | #2 Forts & Fortifications · Arsenals ·… |
| 14 | `ar0001` | HABS AR0001 | Elkhorn Tavern, Telegraph Road, Pea Ridge, Benton County, AR | Arkansas | 11 | 0.6367 | #9 Civic Halls · Galleries & Museums ·… |
| 15 | `ak0413` | HABS AK0413 | Sheldon Jackson College, Richard H. Allen Memorial Hall, Li… | Alaska | 19 | 0.6196 | #33 Colleges · Education · Educational … |
| 16 | `al0901` | HABS AL0901 | Hightower Building, 15 South Lafayette Street, Lafayette, C… | Alabama | 14 | 0.6151 | #29 Railroad Stations · Transportation … |
| 17 | `az0129` | HABS AZ0129 | San Jose de Tumacacori (Mission, Ruins), Tubac, Santa Cruz … | Arizona | 45 | 0.6086 | #36 Catholic Churches · Jesuit (Christi… |
| 18 | `ak0438` | HABS AK0438 | Ed S. Orr Stage Company Superintendent's Residence, Main St… | Alaska | 13 | 0.6138 | #1 Domes · Houses · Domestic Life |
| 19 | `al1352` | HABS AL1352 | Concert Hall, 61 & 67 Dexter Avenue, Montgomery, Montgomery… | Alabama | 16 | 0.5969 | #3 Commercial Facilities · Commerce · … |
| 20 | `ca3305` | HABS CA3305 | Hotel San Diego, 301-385 West Broadway, between State & Uni… | California | 14 | 0.5986 | #12 Hotels · General Stores · Post Offi… |
| 21 | `al0682` | HABS AL0682 | Kenworthy Hall, State Highway 14 (Greensboro Road), Marion,… | Alabama | 17 | 0.5920 | #11 Outbuildings · Houses · Wells |
| 22 | `al0201` | HABS AL0201 | Rosemount, County Road 19, Forkland, Greene County, AL | Alabama | 17 | 0.5892 | #25 Slave Quarters · Outbuildings · Sum… |
| 23 | `ak0268` | HABS AK0268 | City of Saint Paul, Saint Paul, Aleutians West Census Area,… | Alaska | 3 | 0.6596 | #14 Naval Yards & Naval Stations · Mili… |
| 24 | `al1293` | HABS AL1293 | Early Iron Work, Mobile, Mobile County, AL | Alabama | 7 | 0.6193 | #27 Cemetery · Gates · Iron & Steel |
| 25 | `al0711` | HABS AL0711 | Elmoreland, U.S. Highway 241, Glenville, Russell County, AL | Alabama | 16 | 0.5723 | #28 Grand Estates · Plantation Houses ·… |
| 26 | `ak0005` | HABS AK0005 | Russian-American Company Magazin, 101 Marine Way East, Kodi… | Alaska | 13 | 0.5743 | #31 Warehouses · Forts & Fortifications… |
| 27 | `al1325` | HABS AL1325 | Dexter Avenue King Memorial Baptist Church, 454 Dexter Aven… | Alabama | 10 | 0.5858 | #8 Churches · Baptist · Presbyterian |
| 28 | `al1172` | HABS AL1172 | Maxwell Air Force Base, Building No. 690, 255 East Ash Stre… | Alabama | 8 | 0.5886 | #21 Hangars · Base · Aircraft |
| 29 | `ak0045` | HABS AK0045 | Town of Dyea, Skagway, Municipality of Skagway Borough, AK | Alaska | 3 | 0.6170 | #5 Multiple Dwellings · Public Housing… |
| 30 | `ak0111` | HABS AK0111 | Frank Slaven Roadhouse, Yukon River at Coal Creek, Circle, … | Alaska | 5 | 0.5945 | #37 Log Buildings · Sheds · Yukon |
