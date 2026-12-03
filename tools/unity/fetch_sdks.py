#!/usr/bin/env python3
"""SDK, которые нельзя поставить пакетом из реестра: скачиваются перед сборкой в GitHub и в git не попадают.

  Tenjin   — TenjinUnityPackage.unitypackage со страницы Releases репозитория tenjin/tenjin-unity-sdk,
             распаковывается в unity/Assets (ставится всегда; без ключа TENJIN_SDK_KEY он в игре не запускается).
  Firebase — пакеты .tgz с dl.google.com (App, Analytics, Crashlytics, Remote Config), дописываются в
             unity/Packages/manifest.json. Ставится, только когда есть файлы настроек проекта Firebase:
             секреты FIREBASE_GOOGLE_SERVICES_JSON (Android) и FIREBASE_GOOGLE_SERVICE_INFO_PLIST (iOS),
             оба в base64. Без них Firebase в сборку не входит.

Значения секретов в журнал не печатаются. Если что-то не скачалось, сборка идёт дальше без этого SDK.
Запуск: python3 -I tools/unity/fetch_sdks.py
"""
import base64, io, json, os, sys, tarfile, urllib.request

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'unity')
CACHE = os.path.join(ROOT, 'SdkCache')
FIREBASE_VERSIONS = ['12.10.1', '12.10.0', '12.9.0', '12.8.0', '12.6.0', '12.5.0']
FIREBASE_PACKAGES = ['app', 'analytics', 'crashlytics', 'remote-config']


def get(url, headers=None, timeout=120):
    req = urllib.request.Request(url, headers=dict({'User-Agent': 'build-script'}, **(headers or {})))
    with urllib.request.urlopen(req, timeout=timeout) as r:
        return r.read()


def tenjin():
    if os.environ.get('TARGET', '') not in ('Android', 'iOS'):
        print('Tenjin: нужен только на Android и iOS, для этой сборки не ставится')
        return
    headers = {'Accept': 'application/vnd.github+json'}
    if os.environ.get('GITHUB_TOKEN'):
        headers['Authorization'] = 'Bearer ' + os.environ['GITHUB_TOKEN']
    rel = json.loads(get('https://api.github.com/repos/tenjin/tenjin-unity-sdk/releases/latest', headers))
    assets = [a for a in rel.get('assets', []) if a['name'].lower().endswith('.unitypackage')]
    if not assets:
        raise RuntimeError('в выпуске %s нет .unitypackage' % rel.get('tag_name'))
    data = get(assets[0]['browser_download_url'], timeout=300)
    n = 0
    with tarfile.open(fileobj=io.BytesIO(data), mode='r:gz') as tar:
        entries = {}
        for m in tar.getmembers():
            parts = m.name.strip('./').split('/')
            if len(parts) == 2 and m.isfile():
                entries.setdefault(parts[0], {})[parts[1]] = tar.extractfile(m).read()
        for guid, e in entries.items():
            if 'pathname' not in e:
                continue
            path = e['pathname'].decode('utf-8').split('\n')[0].strip()
            if not path.startswith('Assets/') or '..' in path:
                continue
            # менеджер зависимостей уже стоит пакетом вместе с рекламой Google: вторая копия дала бы конфликт
            if path.startswith(('Assets/ExternalDependencyManager', 'Assets/PlayServicesResolver')):
                continue
            dst = os.path.join(ROOT, path)
            if 'asset' in e:
                os.makedirs(os.path.dirname(dst), exist_ok=True)
                with open(dst, 'wb') as f:
                    f.write(e['asset'])
                n += 1
            else:
                os.makedirs(dst, exist_ok=True)
            if 'asset.meta' in e:
                os.makedirs(os.path.dirname(dst), exist_ok=True)
                with open(dst + '.meta', 'wb') as f:
                    f.write(e['asset.meta'])
    print('Tenjin %s: %s, файлов %d' % (rel.get('tag_name'), assets[0]['name'], n))


def secret_file(env, path):
    v = os.environ.get(env, '').strip()
    if not v:
        return False
    try:
        data = base64.b64decode(v, validate=True)
    except Exception:
        data = v.encode('utf-8')   # секрет положили как есть, без base64
    with open(path, 'wb') as f:
        f.write(data)
    return True


ANDROID_PACKAGE = 'com.protekgames.lastray'


def firebase_android_resources(path):
    """Настройки Firebase для Android как ресурсы приложения (google-services.xml).

    Редактор Firebase делает этот файл сам при импорте google-services.json, но при сборке в GitHub он его не создавал:
    приложение собиралось без google_app_id, Firebase на телефоне не запускался и событий не было ни в Firebase,
    ни в Google Analytics. Поэтому файл собирается здесь, до запуска Unity. Значения в журнал не печатаются.
    """
    from xml.sax.saxutils import escape
    with open(path, encoding='utf-8-sig') as f:
        cfg = json.load(f)
    client = None
    for c in cfg.get('client', []):
        if c.get('client_info', {}).get('android_client_info', {}).get('package_name') == ANDROID_PACKAGE:
            client = c
            break
    if client is None:
        raise RuntimeError('в google-services.json нет приложения с пакетом %s: файл взят из другого проекта Firebase '
                           'или приложение в него не добавлено' % ANDROID_PACKAGE)
    info = cfg.get('project_info', {})
    vals = {}
    if info.get('project_number'):
        vals['gcm_defaultSenderId'] = info['project_number']
    if info.get('storage_bucket'):
        vals['google_storage_bucket'] = info['storage_bucket']
    if info.get('project_id'):
        vals['project_id'] = info['project_id']
    if info.get('firebase_url'):
        vals['firebase_database_url'] = info['firebase_url']
    keys = [k.get('current_key') for k in client.get('api_key', []) if k.get('current_key')]
    if keys:
        vals['google_api_key'] = keys[0]
        vals['google_crash_reporting_api_key'] = keys[0]
    app_id = client.get('client_info', {}).get('mobilesdk_app_id')
    if not app_id:
        raise RuntimeError('в google-services.json у приложения %s нет mobilesdk_app_id' % ANDROID_PACKAGE)
    vals['google_app_id'] = app_id
    for o in client.get('oauth_client', []):
        if o.get('client_type') == 3 and o.get('client_id'):
            vals['default_web_client_id'] = o['client_id']
            break
    lib = os.path.join(ROOT, 'Assets', 'Plugins', 'Android', 'FirebaseApp.androidlib')
    os.makedirs(os.path.join(lib, 'res', 'values'), exist_ok=True)
    with open(os.path.join(lib, 'res', 'values', 'google-services.xml'), 'w', encoding='utf-8') as f:
        f.write('<?xml version="1.0" encoding="utf-8"?>\n<resources>\n')
        for k in sorted(vals):
            f.write('  <string name="%s" translatable="false">%s</string>\n' % (k, escape(str(vals[k]))))
        f.write('</resources>\n')
    with open(os.path.join(lib, 'AndroidManifest.xml'), 'w', encoding='utf-8') as f:
        f.write('<?xml version="1.0" encoding="utf-8"?>\n<manifest xmlns:android="http://schemas.android.com/apk/res/android"'
                ' package="com.google.firebase.app.unity" android:versionCode="1" android:versionName="1.0">\n</manifest>\n')
    with open(os.path.join(lib, 'project.properties'), 'w', encoding='utf-8') as f:
        f.write('target=android-9\nandroid.library=true\n')
    print('Firebase: приложение %s в файле настроек найдено, ресурсы Android записаны (%d значений)' % (ANDROID_PACKAGE, len(vals)))


def firebase():
    android = secret_file('FIREBASE_GOOGLE_SERVICES_JSON', os.path.join(ROOT, 'Assets', 'google-services.json'))
    ios = secret_file('FIREBASE_GOOGLE_SERVICE_INFO_PLIST', os.path.join(ROOT, 'Assets', 'GoogleService-Info.plist'))
    target = os.environ.get('TARGET', '')
    if os.environ.get('FIREBASE_PROBE') == 'true' and target == 'Android' and not android:
        # проверка сборки без проекта Firebase: файл-пустышка, данные по нему никуда не уходят
        with open(os.path.join(ROOT, 'Assets', 'google-services.json'), 'w') as f:
            json.dump({'project_info': {'project_number': '100000000000', 'project_id': 'probe-build',
                                        'storage_bucket': 'probe-build.appspot.com'},
                       'client': [{'client_info': {'mobilesdk_app_id': '1:100000000000:android:0000000000000000',
                                                   'android_client_info': {'package_name': 'com.protekgames.lastray'}},
                                   'oauth_client': [], 'api_key': [{'current_key': 'probe-build-key'}],
                                   'services': {'appinvite_service': {'other_platform_oauth_client': []}}}],
                       'configuration_version': '1'}, f)
        android = True
        print('Firebase: пробная сборка с файлом-пустышкой')
    need = android if target == 'Android' else ios if target == 'iOS' else False
    print('Firebase: файл настроек Android %s, iOS %s' % ('есть' if android else 'нет', 'есть' if ios else 'нет'))
    if not need:
        print('Firebase: для сборки %s файла настроек нет, пакеты не ставятся' % (target or 'без платформы'))
        return
    if target == 'Android':
        firebase_android_resources(os.path.join(ROOT, 'Assets', 'google-services.json'))
    os.makedirs(CACHE, exist_ok=True)
    last = None
    for ver in FIREBASE_VERSIONS:
        try:
            files = {}
            for p in FIREBASE_PACKAGES:
                name = 'com.google.firebase.%s' % p
                tgz = '%s-%s.tgz' % (name, ver)
                dst = os.path.join(CACHE, tgz)
                if not os.path.exists(dst):
                    data = get('https://dl.google.com/games/registry/unity/%s/%s' % (name, tgz), timeout=600)
                    with open(dst, 'wb') as f:
                        f.write(data)
                files[name] = 'file:../SdkCache/' + tgz
            manifest = os.path.join(ROOT, 'Packages', 'manifest.json')
            with open(manifest, encoding='utf-8') as f:
                m = json.load(f)
            m['dependencies'].update(files)
            with open(manifest, 'w', encoding='utf-8') as f:
                json.dump(m, f, indent=2)
            print('Firebase %s: пакеты %s' % (ver, ', '.join(FIREBASE_PACKAGES)))
            return
        except Exception as e:
            last = e
    raise RuntimeError('пакеты не скачались: %s' % last)


for name, step in (('Tenjin', tenjin), ('Firebase', firebase)):
    try:
        step()
    except Exception as e:
        print('::warning::%s не подключён: %s' % (name, e))
