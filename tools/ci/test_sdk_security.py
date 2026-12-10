"""Coverage for the SDK security-release guard, without the network."""
import unittest

from check_sdk_security import check


def release(version, security, *sdks, cves=()):
    return {'release-version': version, 'release-date': '2026-01-01', 'security': security,
            'sdk': {'version': sdks[0]}, 'sdks': [{'version': s} for s in sdks],
            'cve-list': [{'cve-id': c} for c in cves]}


RELEASES = [  # newest first, as releases.json lists them
    release('10.0.3', False, '10.0.103', '10.0.203'),
    release('10.0.2', True, '10.0.102', '10.0.202', cves=['CVE-1', 'CVE-2']),
    release('10.0.1', False, '10.0.101', '10.0.201'),
]


class SdkSecurityTests(unittest.TestCase):
    def test_pin_with_every_security_release_passes(self):
        self.assertEqual([], check('10.0.202', RELEASES))
        self.assertEqual([], check('10.0.103', RELEASES))

    def test_pin_behind_a_security_release_names_the_fix_in_its_own_band(self):
        errors = check('10.0.201', RELEASES)
        self.assertEqual(1, len(errors))
        self.assertIn('Move to SDK 10.0.202', errors[0])
        self.assertIn('CVE-1, CVE-2', errors[0])

    def test_unknown_pin_is_an_error(self):
        self.assertEqual(['SDK 10.0.999 is not in the release metadata for its channel'],
                         check('10.0.999', RELEASES))


if __name__ == '__main__':
    unittest.main()
