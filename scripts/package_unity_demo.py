import argparse
import json
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile


def main():
    parser = argparse.ArgumentParser(description="Package the Unity demo with assembled release plugins.")
    parser.add_argument("--plugins", type=Path, required=True)
    parser.add_argument("--notices", type=Path, default=None)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--revision", required=True)
    args = parser.parse_args()
    repository = Path(__file__).resolve().parents[1]
    template = repository / "apps" / "unity-demo"
    plugins = args.plugins.resolve(strict=True)
    notices = (
        args.notices.resolve(strict=True)
        if args.notices is not None
        else (repository / "THIRD-PARTY-NOTICES").resolve(strict=True)
    )
    if not notices.is_file() or notices.stat().st_size == 0:
        parser.error(f"Third-party notices file must be a non-empty file: {notices}")
    output = args.output.resolve()
    if output.is_relative_to(template) or output.is_relative_to(plugins):
        parser.error("Output must be outside the template and plugin directories.")
    output.parent.mkdir(parents=True, exist_ok=True)
    with ZipFile(output, "w", compression=ZIP_DEFLATED) as archive:
        for directory in ("Assets", "Packages", "ProjectSettings"):
            for source in sorted((template / directory).rglob("*")):
                if source.is_file():
                    archive.write(source, "milestro-unity-demo/" + source.relative_to(template).as_posix())
        for source in sorted(plugins.rglob("*")):
            if not source.is_file():
                continue
            relative = source.relative_to(plugins)
            if relative.parts[0] in ("Resources", "Resources.meta"):
                if relative.as_posix() == "Resources.meta":
                    continue
                destination = Path("Assets") / relative
            else:
                destination = Path("Assets/Plugins/Milestro") / relative
            archive.write(source, "milestro-unity-demo/" + destination.as_posix())
        archive.write(template / "README.md", "milestro-unity-demo/README.md")
        archive.write(repository / "LICENSE", "milestro-unity-demo/LICENSE")
        archive.write(notices, "milestro-unity-demo/THIRD-PARTY-NOTICES")
        archive.writestr(
            "milestro-unity-demo/build-info.json",
            json.dumps({"revision": args.revision, "unity": "6000.3.27f2"}, indent=2) + "\n",
        )
    print(f"Packaged Unity demo: {output.name}")


if __name__ == "__main__":
    main()
