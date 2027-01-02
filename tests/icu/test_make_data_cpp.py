"""Regression checks for the portable ICU placeholder and embedded-data generator."""

import hashlib
import importlib.util
from pathlib import Path
import re
import struct
import tempfile
import unittest


REPO_ROOT = Path(__file__).resolve().parents[2]
GENERATOR = REPO_ROOT / "ext/icu-cmake/make_data_cpp.py"
ICUDTL = REPO_ROOT / "ext/icu-cmake/common/icudtl.dat"
UVERNUM = REPO_ROOT / "ext/icu/icu4c/source/common/unicode/uvernum.h"
HIDPI_CONTRACT = (
    REPO_ROOT
    / "apps/unity-plugins/Milestro.Tests/Support/ScreenSpaceHiDpiIntegration/ScreenSpaceHiDpiContract.cs"
)


class IcuDataCodegenTest(unittest.TestCase):
    def load_generator(self):
        spec = importlib.util.spec_from_file_location("make_data_cpp", GENERATOR)
        generator = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(generator)
        return generator

    def generate(self, export_data):
        generator = self.load_generator()
        generator.export_data = export_data
        data = b"icudt79\x00" + bytes(range(24))
        with tempfile.TemporaryDirectory() as directory:
            source = Path(directory) / "input.dat"
            output = Path(directory) / "output.cpp"
            source.write_bytes(data)
            generator.convert(generator.cpp, str(source), str(output))
            text = output.read_text()
        self.assertIn('extern "C" {', text)
        self.assertIn('alignas(16) uint32_t icudt79_dat[] = {', text)
        self.assertNotIn('__attribute__', text)
        self.assertTrue(text.endswith('};\n}\n'))
        initializer = text.split('= {', 1)[1].split('}', 1)[0]
        words = [int(value) for value in re.findall(r'\d+', initializer)]
        return data, words

    def test_placeholder_has_one_zero_word(self):
        _, words = self.generate(False)
        self.assertEqual(words, [0])

    def test_embedded_data_preserves_every_word_without_padding(self):
        data, words = self.generate(True)
        self.assertEqual(words, list(struct.unpack('@8I', data)))

    def test_bundled_icudtl_matches_submodule_major_version(self):
        generator = self.load_generator()
        match = re.search(
            r'^\s*#define\s+U_ICU_VERSION_MAJOR_NUM\s+(\d+)\b',
            UVERNUM.read_text(encoding='utf-8'),
            re.MULTILINE,
        )
        self.assertIsNotNone(match)
        self.assertEqual(generator.get_version_number(str(ICUDTL)), match.group(1))

    def test_bundled_icudtl_matches_hidpi_contract_sha256(self):
        match = re.search(
            r'ExpectedIcuSha256\s*=\s*"([0-9a-f]{64})"',
            HIDPI_CONTRACT.read_text(encoding='utf-8'),
        )
        self.assertIsNotNone(match)
        actual_sha256 = hashlib.sha256(ICUDTL.read_bytes()).hexdigest()
        self.assertEqual(actual_sha256, match.group(1))


if __name__ == "__main__":
    unittest.main()
