"""Coverage for the start-up smoke check run against each published build."""
import os
import sys
import tempfile
import unittest

from smoke_start import logged_errors, stays_running


class SmokeStartTests(unittest.TestCase):
    def test_a_process_that_keeps_running_passes(self):
        self.assertTrue(stays_running([sys.executable, '-c', 'import time; time.sleep(30)'], seconds=1))

    def test_a_process_that_exits_fails(self):
        # A FailFast at start-up (missing ICU, a missing native library) exits at once.
        self.assertFalse(stays_running([sys.executable, '-c', 'raise SystemExit(134)'], seconds=1))

    def test_a_process_that_exits_cleanly_also_fails(self):
        self.assertFalse(stays_running([sys.executable, '-c', 'pass'], seconds=1))


class LoggedErrorsTests(unittest.TestCase):
    # The app keeps running after an error on the UI thread (it shows a dialog), so a missing
    # Native AOT path in a page or view surfaces only in the log.
    def write_log(self, root, text):
        folder = os.path.join(root, 'a', 'PCEdit')
        os.makedirs(folder)
        with open(os.path.join(folder, 'pcedit.log'), 'w', encoding='utf-8') as log:
            log.write(text)

    def test_an_unexpected_error_in_the_log_is_reported(self):
        with tempfile.TemporaryDirectory() as root:
            self.write_log(root, 'started\n2026-12-08T10:00:00Z Unexpected error: System.MissingMethodException\n')
            self.assertEqual(['2026-12-08T10:00:00Z Unexpected error: System.MissingMethodException'],
                             logged_errors([root]))

    def test_fatal_and_unobserved_task_errors_are_reported(self):
        with tempfile.TemporaryDirectory() as root:
            self.write_log(root, 'x Fatal error: boom\ny Unobserved task error: bang\n')
            self.assertEqual(2, len(logged_errors([root])))

    def test_a_clean_log_or_no_log_reports_nothing(self):
        with tempfile.TemporaryDirectory() as root:
            self.assertEqual([], logged_errors([root, os.path.join(root, 'missing')]))
            self.write_log(root, 'Saved.\n')
            self.assertEqual([], logged_errors([root]))


if __name__ == '__main__':
    unittest.main()
