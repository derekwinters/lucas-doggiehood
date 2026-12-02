"""The concept scenes' front setback matches the house design spec (#852), on plain data:
no Blender needed.

  python3 -m unittest discover -s art-source/blender/tests

dh_scene.py imports bpy, so its module constants are read from the source with ast
instead of importing it.
"""
import ast
import os
import unittest

TESTS = os.path.dirname(os.path.abspath(__file__))
SCENE = os.path.join(os.path.dirname(TESTS), "dh_scene.py")

SPEC_FRONT_SETBACK = 3.75       # house-design.md: sidewalk outer edge -> front line
SPEC_FRONT_D = 9.5              # house-design.md: street centreline -> front line
TOL = 1e-9


def scene_constants():
    """Every simple numeric module-level assignment in dh_scene.py, evaluated in order."""
    tree = ast.parse(open(SCENE).read(), SCENE)
    values = {}
    for node in tree.body:
        if isinstance(node, ast.Assign) and len(node.targets) == 1 and isinstance(node.targets[0], ast.Name):
            try:
                values[node.targets[0].id] = eval(compile(ast.Expression(node.value), SCENE, "eval"),
                                                  {"__builtins__": {}}, dict(values))
            except Exception:
                continue
    return values


class FrontSetback(unittest.TestCase):
    def test_the_scene_setback_is_the_spec_setback(self):
        self.assertAlmostEqual(scene_constants()["FRONT_SETBACK"], SPEC_FRONT_SETBACK, delta=TOL)

    def test_the_scene_front_line_is_9_5_m_from_the_street_centreline(self):
        self.assertAlmostEqual(scene_constants()["FRONT_D"], SPEC_FRONT_D, delta=TOL)


if __name__ == "__main__":
    unittest.main()
