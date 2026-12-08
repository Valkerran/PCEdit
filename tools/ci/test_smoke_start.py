"""Coverage for the start-up smoke check run against each published build."""
import sys
import unittest

from smoke_start import stays_running


class SmokeStartTests(unittest.TestCase):
    def test_a_process_that_keeps_running_passes(self):
        self.assertTrue(stays_running([sys.executable, '-c', 'import time; time.sleep(30)'], seconds=1))

    def test_a_process_that_exits_fails(self):
        # A FailFast at start-up (missing ICU, a missing native library) exits at once.
        self.assertFalse(stays_running([sys.executable, '-c', 'raise SystemExit(134)'], seconds=1))

    def test_a_process_that_exits_cleanly_also_fails(self):
        self.assertFalse(stays_running([sys.executable, '-c', 'pass'], seconds=1))


if __name__ == '__main__':
    unittest.main()
