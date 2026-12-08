"""Export only visible Dayloom user/assistant messages from a local Codex JSONL.

Usage: python scripts/export-ai-history.py <local-jsonl-file>
No analysis, system/developer prompts, credentials, tool payloads or unrelated chat.
"""
import json
import re
import sys
from pathlib import Path

source = Path(sys.argv[1])
destination = Path(__file__).resolve().parents[1] / "docs/ai/01-conversation.md"
messages = []
started = False
for line in source.open(encoding="utf-8"):
    try:
        record = json.loads(line)
    except json.JSONDecodeError:
        continue
    payload = record.get("payload", {})
    if record.get("type") != "response_item" or payload.get("type") != "message":
        continue
    role = payload.get("role")
    if role not in ("user", "assistant") or payload.get("channel") == "analysis":
        continue
    text = "\n".join(block.get("text", "") for block in payload.get("content", [])
                     if block.get("type") in ("input_text", "output_text"))
    if role == "user" and "Тестовые задания для программистов" in text and ".net 10" in text.lower():
        started = True
    if not started or not text or text.startswith(("<environment_context>", "<skill>", "::browser-complete")):
        continue
    text = re.sub(r"\[\$grill-me\]\([^)]*\)", "`grill-me` (интервью по требованиям)", text)
    text = re.sub(r"C:[\\/]+Users[\\/]+[^\s<>\n]+", "[локальный путь удалён]", text)
    text = re.sub(r"gh[pousr]_[A-Za-z0-9_]+|sk-[A-Za-z0-9_-]{16,}", "[секрет удалён]", text)
    title = "Пользователь" if role == "user" else "Codex"
    text = "\n".join(line.rstrip() for line in text.splitlines()).strip()
    messages.append(f"## {record.get('timestamp', '')} — {title}\n\n{text}\n")

header = "# История работы с AI\n\nФактические видимые сообщения из локального журнала Codex, в хронологическом порядке (UTC). Экспорт ограничен заданием Dayloom. Системные инструкции, внутренние рассуждения, технические вызовы инструментов и предыдущие несвязанные задачи исключены. Локальные личные пути и возможные токены удаляются. Код, созданный через инструменты, находится в исходниках и истории Git; здесь он повторно не разворачивается. Это выборочный экспорт, а не восстановленный или придуманный диалог.\n\n"
destination.write_text(header + "\n".join(messages), encoding="utf-8")
print(f"Exported {len(messages)} visible messages")

if len(sys.argv) > 2:
    findings = []
    for index, filename in enumerate(sys.argv[2:], 1):
        for line in Path(filename).open(encoding="utf-8"):
            try:
                record = json.loads(line)
            except json.JSONDecodeError:
                continue
            payload = record.get("payload", {})
            if (record.get("type") != "response_item" or payload.get("type") != "message"
                    or payload.get("role") != "assistant" or payload.get("channel") == "analysis"):
                continue
            text = "\n".join(block.get("text", "") for block in payload.get("content", [])
                             if block.get("type") == "output_text")
            text = re.sub(r"C:[\\/]+Users[\\/]+[^\s<>\n`]+", "[локальный путь удалён]", text)
            text = "\n".join(line.rstrip() for line in text.splitlines()).strip()
            if text:
                findings.append(f"## Проверка {index} — {record.get('timestamp', '')}\n\n{text}\n")
    destination.with_name("02-fact-checks.md").write_text(
        "# Дополнительные AI-проверки до реализации\n\n"
        "Ниже фактические ответы двух вспомогательных агентов в порядке запуска: проверка требований/RSS, затем окружения. "
        "Их исходные запросы в локальном журнале зашифрованы и недоступны для читаемого экспорта; они не восстановлены задним числом. "
        "Служебное окружение, внутренние рассуждения и вызовы инструментов исключены. Это снимки состояния до реализации, не текущее состояние проекта.\n\n"
        + "\n".join(findings), encoding="utf-8")
