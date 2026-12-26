import io
import unittest
import zipfile
from unittest.mock import patch
import store_publish as s

class PublisherTests(unittest.TestCase):
    def package(self, version='1.8.29.0', arch='x64', publisher_display_name='PakerSoft.com'):
        out = io.BytesIO()
        with zipfile.ZipFile(out, 'w') as archive:
            archive.writestr('AppxManifest.xml', f'<Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10"><Identity Name="Example.Paker" Publisher="CN=Test" Version="{version}" ProcessorArchitecture="{arch}"/><Properties><PublisherDisplayName>{publisher_display_name}</PublisherDisplayName></Properties></Package>')
        return out.getvalue()

    def test_identity_accepts_expected(self):
        self.assertEqual(s.read_identity(self.package(), '1.8.29.0')['Name'], 'Example.Paker')

    def test_identity_rejects_wrong_arch_and_version(self):
        for package in (self.package(arch='arm64'), self.package(version='1.8.28.0')):
            with self.assertRaises(s.SafetyError):
                s.read_identity(package, '1.8.29.0')

    def test_rejects_wrong_publisher_display_name(self):
        with self.assertRaisesRegex(s.SafetyError, 'PublisherDisplayName'):
            s.read_identity(self.package(publisher_display_name='Jacek Kusa'), '1.8.29.0')

    def test_invalid_archive(self):
        with self.assertRaises(s.SafetyError):
            s.read_identity(b'not a zip file', '1.8.29.0')

    def test_clone_retains_existing_metadata_and_packages(self):
        original = {'listings':{'en-us':{'description':'keep'}}, 'applicationPackages':[{'fileName':'old.msix','fileStatus':'Uploaded','id':'123'}], 'pricing':{'priceId':'Free'}, 'friendlyName':'old'}
        draft = s.make_draft_body(original, 'new.msix', 'v1.8.29', 'a'*64)
        self.assertEqual(original['applicationPackages'], draft['applicationPackages'][:-1])
        self.assertEqual(draft['applicationPackages'][-1]['fileStatus'], 'PendingUpload')
        self.assertEqual(original['listings'], draft['listings'])
        self.assertEqual(original['pricing'], draft['pricing'])
        self.assertEqual(len(original['applicationPackages']), 1)

    def test_pending_submission_blocks_without_write(self):
        app = {'id':s.APP,'packageIdentityName':'Example.Paker','publisherName':'CN=Test','pendingApplicationSubmission':{'id':'123'}}
        with patch.object(s,'store_call',return_value=app) as call:
            with self.assertRaisesRegex(s.SafetyError,'Existing Store submission'):
                s.check_store('fake', {'Name':'Example.Paker','Publisher':'CN=Test','Version':'1.8.29.0'})
            call.assert_called_once_with('fake','')

    def test_draft_rechecks_and_never_overwrites(self):
        with patch.object(s,'store_call',return_value={'pendingApplicationSubmission':{'id':'123'}}) as call:
            with self.assertRaisesRegex(s.SafetyError,'Store state changed'):
                s.draft('fake',{},'new.msix',b'fake','v1.8.29','a'*64,'25')
            call.assert_called_once_with('fake','')

    def test_old_version_rejected(self):
        app={'id':s.APP,'packageIdentityName':'Example.Paker','publisherName':'CN=Test','lastPublishedApplicationSubmission':{'id':'234'}}
        with patch.object(s,'store_call',side_effect=[app,{'applicationPackages':[{'version':'1.9.0.0'}]}]):
            with self.assertRaisesRegex(s.SafetyError,'New version'):
                s.check_store('fake',{'Name':'Example.Paker','Publisher':'CN=Test','Version':'1.8.29.0'})

    def test_upload_rejects_unexpected_host(self):
        with patch.object(s,'request') as req:
            with self.assertRaises(s.SafetyError):
                s.upload_zip('https://evil.example/secret?x=1',b'zip')
            req.assert_not_called()

    def test_metadata_ignores_only_server_generated_values(self):
        old={'id':'1','status':'Published','friendlyName':'old','pricing':{'priceId':'Free','isAdvancedPricingModel':False},'listings':{'en-us':{'baseListing':{'title':'Paker'}}},'applicationPackages':[{'fileName':'old.msix','id':'123'}]}
        import copy
        new=copy.deepcopy(old)
        new.update(id='2', status='PendingCommit', friendlyName=None)
        new['pricing']['isAdvancedPricingModel']=True
        new['applicationPackages'].append({'fileName':'new.msix'})
        s.verify_metadata(old,new,'new.msix')
        new['listings']['en-us']['baseListing']['title']='Wrong title'
        with self.assertRaisesRegex(s.SafetyError,'metadata differs'):
            s.verify_metadata(old,new,'new.msix')

    def test_package_platform_difference_blocks(self):
        import copy
        old={'applicationPackages':[{'fileName':'old.msix','targetPlatform':'Windows10'}]}
        new=copy.deepcopy(old)
        new['applicationPackages'][0]['targetPlatform']=None
        new['applicationPackages'].append({'fileName':'new.msix'})
        with self.assertRaisesRegex(s.SafetyError,'Retained package metadata differs'):
            s.verify_metadata(old,new,'new.msix')

    def test_uploaded_zip_digest(self):
        import hashlib
        data=b'example package'
        with patch.object(s,'request',return_value=s.make_zip('new.msix',data)):
            url='https://example.blob.core.windows.net/test?sig=example'
            s.require_uploaded_zip(url,'new.msix',hashlib.sha256(data).hexdigest())
            with self.assertRaisesRegex(s.SafetyError,'digest mismatch'):
                s.require_uploaded_zip(url,'new.msix','a'*64)

if __name__ == '__main__':
    unittest.main()
