# City models

The city's cars, trees, street furniture and room furniture are Blender models from the Model-Storage collection. These scripts bring them into the game, and make new ones for the collection.

- **`bring.py`** copies the models in its list to `Assets/Resources/City`: an FBX each, turned to face z, thinned where needed, weathered, and painted onto four shared texture sheets (`Vehicles`, `Street`, `Small`, `Rooms`) so they draw together. `models.json` lists them.
- **`make.py`** builds the models made for this city and puts them in the collection (`Assets/Models/RE4R`): Delivery van, Works van, Ambulance, Abandoned bus, Builder's skip, Concrete barrier, Quarantine sign, Bicycle.
- **`street.py`**, **`collection.py`**: shapes and materials for `make.py`; reading the collection's files.

## Adding a model to the city

1. Add a line to a list in `bring.py` (what the options do is written above the lists).
2. Run `python bring.py "Name"`.
3. Place it in `Assets/Scripts/RE4LeftBehind.cs`: `Left("Name", x, s, y, heading, surface, width, height, depth)`. The sizes are the box you bump into.

## Running

Needs Python 3.13 with `pip install bpy==5.3.1 numpy pillow`, and the collection (with its LFS files) next to this repository or at `MODEL_STORAGE`.

```
python bring.py              # what hasn't been brought in yet
python bring.py "Bed"        # this one again
python bring.py all          # everything, about 3 minutes with JOBS=4
python make.py               # rebuild the new models in the collection
```

`baked/` holds work in progress and isn't kept in Git.
