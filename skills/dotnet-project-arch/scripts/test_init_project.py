"""Verify optional worker rendering using only the Python standard library."""

import contextlib
import io
import itertools
import json
from pathlib import Path
import tempfile
import unittest
import xml.etree.ElementTree as ET

import init_project


class WorkerRenderingTests(unittest.TestCase):
    def test_template_copyright_uses_company_token(self):
        template = Path(init_project.__file__).resolve().parent.parent / "assets" / "template"
        for path in template.rglob("*.cs"):
            for line in path.read_text(encoding="utf-8").splitlines():
                if "copyright" in line.casefold():
                    self.assertEqual("// Copyright (c) {{Company}}. All rights reserved.", line, str(path))

    def test_worker_is_disabled_by_default_and_flags_are_exclusive(self):
        args = init_project.parse_args(["--name", "Acme.Orders", "--output", "unused"])
        self.assertFalse(args.with_worker)
        self.assertFalse(args.with_sample)
        self.assertTrue(args.with_tenant)
        with contextlib.redirect_stderr(io.StringIO()), self.assertRaises(SystemExit) as result:
            init_project.parse_args(["--name", "Acme.Orders", "--output", "unused", "--with-worker", "--no-worker"])
        self.assertEqual(2, result.exception.code)

    def test_nested_distinct_conditionals(self):
        text = "// {{#IF_WORKER}}\nworker\n// {{#IF_SAMPLE}}\nsample\n// {{#ENDIF_SAMPLE}}\n// {{#ENDIF_WORKER}}\n"
        for sample, worker in itertools.product((False, True), repeat=2):
            rendered = init_project.apply_conditionals(text, False, sample, worker)
            self.assertEqual(worker, "worker" in rendered)
            self.assertEqual(worker and sample, "sample" in rendered)
            self.assertNotIn("{{#", rendered)

    def test_all_eight_renderings_have_valid_files_and_references(self):
        template = Path(init_project.__file__).resolve().parent.parent / "assets" / "template"
        for relative in init_project.SAMPLE_ONLY_FILES | init_project.WORKER_ONLY_FILES:
            self.assertTrue((template / relative).is_file(), relative)
        tokens = init_project.build_tokens("Acme.Orders", "Acme", "Orders", None, None, "2026-12-18")
        with tempfile.TemporaryDirectory(prefix="dotnet-worker-render-") as temporary:
            for tenant, sample, worker in itertools.product((False, True), repeat=3):
                with self.subTest(tenant=tenant, sample=sample, worker=worker):
                    output = Path(temporary) / f"t{int(tenant)}s{int(sample)}w{int(worker)}"
                    init_project.render_project(template, output, tokens, tenant, sample, False, with_worker=worker)
                    self.assertEqual([], init_project.audit_output(output))
                    self.assertEqual(worker, (output / "src/app/worker").exists())
                    self.assertEqual(worker, (output / "src/core/Acme.Orders/QueueConsumer").exists())
                    self.assertEqual(worker, (output / "src/core/Acme.Orders.Abstractions/Core/Services/QueueConsumer").exists())
                    self.assertEqual(worker, (output / "src/app/webapi/Acme.Orders.WebApi/QueueProviderHostedService.cs").exists())
                    self.assertEqual(worker, (output / "tests/Acme.Orders.WebApi.Tests/WorkerHostTests.cs").exists())
                    self.assertEqual(worker, (output / "docker/worker").exists())
                    self.assertEqual(sample, (output / "src/core/Acme.Orders/Sample/SampleService.cs").exists())
                    self.assertEqual(tenant, (output / "src/core/Acme.Orders.Abstractions/BuildingBlocks/ITenant.cs").exists())
                    for relative in (
                        "src/core/Acme.Orders/QueueConsumer/Handlers/SampleUpdateMessageHandler.cs",
                        "src/core/Acme.Orders/Sample/SampleQueueService.cs",
                        "src/core/Acme.Orders.Abstractions/Core/Services/Sample/ISampleQueueService.cs",
                        "src/app/worker/Acme.Orders.QueueConsumer.Worker/HealthChecks/WorkerDatabaseHealthCheck.cs",
                    ):
                        self.assertEqual(worker and sample, (output / relative).exists(), relative)
                    for path in output.rglob("*.json"):
                        json.loads(path.read_text(encoding="utf-8"))
                    for path in output.rglob("*.cs"):
                        for line in path.read_text(encoding="utf-8").splitlines():
                            if "copyright" in line.casefold():
                                self.assertEqual("// Copyright (c) Acme. All rights reserved.", line, str(path))
                    for pattern in ("*.csproj", "*.slnx", "*.dcproj"):
                        for path in output.rglob(pattern):
                            root = ET.parse(path).getroot()
                            for reference in root.iter("ProjectReference"):
                                self.assertTrue((path.parent / reference.attrib["Include"]).is_file(), str(path))
                    solution = ET.parse(output / "Orders.slnx").getroot()
                    for project in solution.iter("Project"):
                        self.assertTrue((output / project.attrib["Path"]).is_file())
                    readme = (output / "README.md").read_text(encoding="utf-8")
                    self.assertEqual(worker, "worker/docker-compose.yml" in readme)
                    self.assertEqual(worker and sample, "/update-tasks" in readme)
                    self.assertTrue((output / "src/providers/queue/Acme.Orders.Queue.Redis/RedisQueueProvider.cs").is_file())

    def test_audit_rejects_unprocessed_conditionals(self):
        with tempfile.TemporaryDirectory(prefix="dotnet-worker-audit-") as temporary:
            output = Path(temporary)
            (output / "probe.txt").write_text("// {{#IF_WORKER}}\n{{Unknown}}\n// {{#ENDIF_WORKER}}\n", encoding="utf-8")
            self.assertEqual(3, len(init_project.audit_output(output)))


if __name__ == "__main__":
    unittest.main()
