#!/usr/bin/env python3
"""Validate a Paker release and optionally stage a package-only Store submission.
No certification commit or deletion is performed by this script.
"""
import argparse
import copy
import hashlib
import io
import json
import os
import re
import sys
import urllib.error
import urllib.parse
import urllib.request
import xml.etree.ElementTree as ET
import zipfile

REPO = 'jkusa87-art/Paker'
APP = '9NNGTRHJCNMQ'
API = 'https://manage.devcenter.microsoft.com/v1.0/my/applications/' + APP
MAX_BYTES = 512 * 1024 * 1024

class SafetyError(Exception):
    pass

class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        return None

PRIVATE_OPENER = urllib.request.build_opener(NoRedirect())

def require(condition, message):
    if not condition:
        raise SafetyError(message)

def request(url, stage, *, method='GET', data=None, headers=None, private=False, limit=MAX_BYTES):
    try:
        req = urllib.request.Request(url, data=data, headers=headers or {}, method=method)
        opener = PRIVATE_OPENER.open if private else urllib.request.urlopen
        with opener(req, timeout=180) as response:
            result = response.read(limit + 1)
            require(len(result) <= limit, stage + ': response exceeds size limit')
            return result
    except urllib.error.HTTPError as error:
        raise SafetyError(f'{stage}: HTTP {error.code}') from None
    except (urllib.error.URLError, TimeoutError, OSError):
        raise SafetyError(stage + ': network error') from None

def as_json(payload, stage):
    try:
        value = json.loads(payload)
    except (ValueError, UnicodeError):
        raise SafetyError(stage + ': invalid JSON') from None
    require(isinstance(value, dict), stage + ': unexpected JSON')
    return value

def release_package(tag):
    require(re.fullmatch(r'v\d+\.\d+\.\d+', tag, re.ASCII), 'Invalid release tag; expected vMAJOR.MINOR.PATCH')
    version = tag[1:] + '.0'
    filename = 'Paker-' + tag[1:] + '-Store.msix'
    release = as_json(request(f'https://api.github.com/repos/{REPO}/releases/tags/{tag}', 'Read GitHub release', headers={'Accept': 'application/vnd.github+json', 'User-Agent': 'PakerSoft-Store-Publisher'}, limit=4*1024*1024), 'GitHub release')
    require(release.get('tag_name') == tag and release.get('draft') is False and release.get('prerelease') is False, 'Release is not a stable published release')
    assets = [a for a in release.get('assets', []) if a.get('name') == filename]
    require(len(assets) == 1, 'Expected exactly one Store MSIX asset')
    asset = assets[0]
    digest = asset.get('digest') or ''
    require(re.fullmatch(r'sha256:[0-9a-f]{64}', digest), 'GitHub release asset has no valid SHA256 digest')
    url = f'https://github.com/{REPO}/releases/download/{tag}/{filename}'
    require(asset.get('browser_download_url') == url and 0 < int(asset.get('size', 0)) <= MAX_BYTES, 'Unexpected release asset URL or size')
    package = request(url, 'Download MSIX')
    require(len(package) == asset['size'] and hashlib.sha256(package).hexdigest() == digest[7:], 'Release MSIX SHA256 or size mismatch')
    identity = read_identity(package, version)
    print(f'Package integrity verified: {filename} ({version}, x64)')
    return filename, package, identity, digest[7:]

def read_identity(package, version):
    try:
        with zipfile.ZipFile(io.BytesIO(package)) as archive:
            require(archive.testzip() is None, 'MSIX archive corrupt')
            require(archive.getinfo('AppxManifest.xml').file_size < 1024*1024, 'MSIX manifest exceeds size limit')
            root = ET.fromstring(archive.read('AppxManifest.xml'))
            ident = root.find('{*}Identity')
            require(ident is not None, 'MSIX has no package identity')
            identity = ident.attrib
            display = root.find('{*}Properties/{*}PublisherDisplayName')
            require(display is not None and display.text == 'PakerSoft.com', 'MSIX PublisherDisplayName must be PakerSoft.com')
    except (zipfile.BadZipFile, KeyError, ET.ParseError, RuntimeError):
        raise SafetyError('Cannot read MSIX manifest') from None
    require(identity.get('Version') == version and identity.get('ProcessorArchitecture', '').lower() == 'x64', 'Unexpected package version or architecture')
    return identity

def token():
    tenant, client, secret = (os.environ.get(k, '') for k in ('TENANT_ID','CLIENT_ID','CLIENT_SECRET'))
    require(re.fullmatch(r'[0-9a-fA-F-]{36}', tenant) and re.fullmatch(r'[0-9a-fA-F-]{36}', client) and secret, 'Missing or invalid Entra credentials')
    form = urllib.parse.urlencode(dict(grant_type='client_credentials', client_id=client, client_secret=secret, resource='https://manage.devcenter.microsoft.com')).encode()
    result = as_json(request(f'https://login.microsoftonline.com/{tenant}/oauth2/token', 'Entra authentication', method='POST', data=form, headers={'Content-Type':'application/x-www-form-urlencoded'}, private=True, limit=1024*1024), 'Entra token')
    value = result.get('access_token')
    require(isinstance(value, str) and value, 'Entra token missing')
    return value

def store_call(access, suffix, method='GET', body=None):
    data = json.dumps(body).encode() if body is not None else (b'' if method=='POST' else None)
    payload = request(API+suffix, f'Store {method}', method=method, data=data, headers={'Authorization':'Bearer '+access,'Content-Type':'application/json'}, private=True, limit=16*1024*1024)
    return as_json(payload, 'Store') if payload else {}

def submission_id(app, field):
    value = str((app.get(field) or {}).get('id') or '0')
    require(re.fullmatch(r'[0-9]+', value), 'Unexpected Store submission identifier')
    return value

def version_tuple(value):
    require(isinstance(value, str) and re.fullmatch(r'\d+\.\d+\.\d+\.\d+', value), 'Unexpected existing Store package version')
    return tuple(map(int, value.split('.')))

def check_store(access, identity):
    app = store_call(access, '')
    require(app.get('id') == APP and app.get('packageIdentityName') == identity.get('Name') and app.get('publisherName') == identity.get('Publisher'), 'MSIX identity does not match Store record')
    require(submission_id(app, 'pendingApplicationSubmission') == '0', 'Existing Store submission; left untouched')
    last = submission_id(app, 'lastPublishedApplicationSubmission')
    require(last != '0', 'No previous published Store submission')
    previous = store_call(access, '/submissions/'+last)
    packages = previous.get('applicationPackages') or []
    require(packages and all(version_tuple(p.get('version')) < version_tuple(identity['Version']) for p in packages), 'New version is not greater than all published packages')
    print('Store identity and version verified; no pending submission')
    return last

def make_draft_body(clone, filename, tag, digest):
    body = copy.deepcopy(clone)
    packages = body.get('applicationPackages')
    require(isinstance(packages, list) and packages, 'Clone contains no existing packages')
    require(all(p.get('fileStatus') == 'Uploaded' for p in packages), 'Unexpected existing package status; draft left for review')
    require(all(p.get('fileName') != filename for p in packages), 'Package already present; draft left for review')
    # Existing packages remain intact. Microsoft validates package applicability at ingestion.
    packages.append({'fileName':filename, 'fileStatus':'PendingUpload', 'minimumDirectXVersion':'None', 'minimumSystemRam':'None'})
    # friendlyName is generated by Partner Center and may be absent from API responses.
    return body

def make_zip(filename, package):
    out = io.BytesIO()
    with zipfile.ZipFile(out, 'w', compression=zipfile.ZIP_STORED) as archive:
        archive.writestr(filename, package)
    return out.getvalue()

def upload_zip(sas, payload):
    parsed = urllib.parse.urlparse(sas)
    require(parsed.scheme == 'https' and parsed.hostname and parsed.hostname.endswith('.blob.core.windows.net') and parsed.query and not parsed.username and not parsed.password and parsed.port in (None,443), 'Unexpected Store upload destination')
    request(sas, 'Upload Store ZIP', method='PUT', data=payload, headers={'x-ms-blob-type':'BlockBlob','x-ms-version':'2021-12-02','Content-Type':'application/zip','Content-Length':str(len(payload))}, private=True, limit=1024*1024)

def require_uploaded_zip(sas, filename, digest):
    parsed = urllib.parse.urlparse(sas)
    require(parsed.scheme == 'https' and parsed.hostname and parsed.hostname.endswith('.blob.core.windows.net') and not parsed.username and not parsed.password and parsed.port in (None,443), 'Unexpected Store upload destination')
    payload = request(sas, 'Read uploaded ZIP', private=True)
    try:
        with zipfile.ZipFile(io.BytesIO(payload)) as archive:
            require(archive.namelist() == [filename] and hashlib.sha256(archive.read(filename)).hexdigest() == digest, 'Uploaded MSIX digest mismatch')
    except (zipfile.BadZipFile, KeyError, RuntimeError):
        raise SafetyError('Cannot read uploaded ZIP') from None

def verify_metadata(published, current, filename):
    def normalized(value):
        result = copy.deepcopy(value)
        for key in ('id','status','statusDetails','fileUploadUrl','applicationPackages','friendlyName'):
            result.pop(key,None)
        result.get('pricing', {}).pop('isAdvancedPricingModel',None)
        return result
    require(normalized(published) == normalized(current), 'Store metadata differs from published listing; do not certify')
    old = published.get('applicationPackages', [])
    retained = [p for p in current.get('applicationPackages', []) if p.get('fileName') != filename]
    require(old == retained, 'Retained package metadata differs; do not certify')

def draft(access, identity, filename, package, tag, digest, last):
    # Recheck just before writing. Never delete or overwrite any pending draft.
    app = store_call(access, '')
    require(submission_id(app, 'pendingApplicationSubmission') == '0' and submission_id(app, 'lastPublishedApplicationSubmission') == last, 'Store state changed since preflight; stop')
    clone = store_call(access, '/submissions', method='POST')
    sid = str(clone.get('id') or '')
    require(re.fullmatch(r'[0-9]+', sid) and clone.get('status') == 'PendingCommit', 'Unexpected cloned submission; inspect Partner Center')
    sas = clone.get('fileUploadUrl')
    require(isinstance(sas, str) and sas, 'Clone upload URL missing; inspect Partner Center')
    body = make_draft_body(clone, filename, tag, digest)
    store_call(access, '/submissions/'+sid, method='PUT', body=body)
    upload_zip(sas, make_zip(filename, package))
    current = store_call(access, '/submissions/'+sid)
    live = store_call(access, '')
    require(submission_id(live, 'pendingApplicationSubmission') == sid and current.get('status') == 'PendingCommit', 'Draft identifier or status changed; review')
    require(sum(p.get('fileName') == filename and p.get('fileStatus') in ('PendingUpload','Uploaded') for p in current.get('applicationPackages', [])) == 1, 'Expected package missing from draft; inspect Partner Center')
    require_uploaded_zip(sas, filename, digest)
    previous = store_call(access, '/submissions/'+last)
    verify_metadata(previous, current, filename)
    print('MSIX uploaded to draft. Review existing and new package coverage in Partner Center. No submission committed.')

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--tag', required=True)
    parser.add_argument('--mode', choices=['check','draft'],default='check')
    args = parser.parse_args()
    filename, package, identity, digest = release_package(args.tag)
    access = token()
    last = check_store(access, identity)
    if args.mode == 'draft':
        draft(access, identity, filename, package, args.tag, digest, last)
    else:
        print('Read-only preflight passed. No Store submission changed.')

if __name__ == '__main__':
    try:
        main()
    except SafetyError as error:
        print('::error::'+str(error), file=sys.stderr)
        sys.exit(1)
    except Exception:
        print('::error::Unexpected publisher error; inspect code without logging secrets or Store response bodies', file=sys.stderr)
        sys.exit(1)
