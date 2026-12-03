#!/usr/bin/env python3
"""Export SkySuite round journals to linked CSV tables using the standard library."""

import argparse
import csv
import json
import math
import re
import shutil
import sys
from contextlib import ExitStack
from pathlib import Path
from tempfile import TemporaryDirectory


TABLES = {
    "rounds.csv": (
        "SessionId", "SourcePath", "JournalVersion", "Complete", "StartRecorded", "EndRecorded", "TruncatedTail",
        "Game", "GameVersion", "ParticipantCode", "InputSource", "CapturePoses",
        "StartedUtc", "EndedUtc", "EndReason", "Score", "SuccessfulSelections",
        "ElapsedSeconds", "ActiveSeconds", "PausedSeconds", "WallSeconds",
        "LastRecordedActiveSeconds", "LastRecordedWallSeconds", "RecordedRows",
        "SequenceGaps", "DroppedRecords", "OpportunityStarts", "OpportunityEnds",
        "OpportunitiesMissingStart", "OpportunitiesMissingEnd",
        "SelectionsMissingOpportunityStart", "OpportunityDenominatorsComplete",
        "Settings", "Calibration", "Environment",
    ),
    "opportunities.csv": (
        "SessionId", "SourcePath", "OpportunityId", "TargetId", "TargetKind",
        "TargetIndex", "StartRecorded", "EndRecorded", "OpenSequence", "CloseSequence",
        "StartedActiveSeconds", "EndedActiveSeconds", "StartedWallSeconds",
        "EndedWallSeconds", "StartedWorldSeconds", "EndedWorldSeconds",
        "DurationSeconds", "EndReason", "Censored", "InputModes", "TargetPosition",
        "CalibratedTargetPosition", "OpenContext", "CloseContext",
    ),
    "selections.csv": (
        "SessionId", "SourcePath", "Sequence", "ActiveSeconds", "WallSeconds", "WorldSeconds",
        "TargetId", "Kind", "Method", "Points", "OpportunityId", "OpportunityStartRecorded",
        "TimeToSelection", "TimeFromOpportunitySeconds", "WorldCreatedSeconds",
        "AvailableSessionSeconds", "WorldPosition", "CalibratedPosition", "Detail",
    ),
}


class ExportError(Exception):
    """An invalid input journal or output destination."""


def discover(inputs):
    journals = set()
    for argument in inputs:
        path = argument.resolve()
        if path.is_dir():
            journals.update(item.resolve() for item in path.rglob("round.jsonl") if item.is_file())
        elif path.is_file():
            journals.add(path)
        else:
            raise ExportError(f"Input does not exist: {argument}")
    if not journals:
        raise ExportError("No round.jsonl files found in the supplied inputs.")
    return sorted(journals)


def invalid(path, line, message):
    raise ExportError(f"{path}:{line}: {message}")


def looks_truncated(text, error):
    # A final unterminated line is recoverable only when it ends mid-record.
    # A fully written invalid row must still be reported, including the last row.
    text = text.rstrip()
    if not text.lstrip().startswith("{"):
        return False
    remaining = text[error.pos:]
    if not remaining or error.msg.startswith("Unterminated string"):
        return True
    if error.msg == "Expecting value":
        return any(token.startswith(remaining) for token in ("true", "false", "null", "-"))
    if error.msg == "Expecting ',' delimiter":
        return re.fullmatch(r"(?:[eE][+-]?|\.)", remaining) is not None
    if error.msg == "Invalid \\uXXXX escape":
        return re.fullmatch(r"u[0-9a-fA-F]{0,4}", remaining) is not None
    return False


def reject_constant(value):
    raise ValueError(f"{value} is not a JSON number")


def read_records(path):
    with path.open("rb") as journal:
        for line, raw in enumerate(journal, start=1):
            terminated = raw.endswith(b"\n")
            encoding = "utf-8-sig" if line == 1 else "utf-8"
            utf8_cut_short = False
            try:
                text = raw.decode(encoding)
            except UnicodeDecodeError as error:
                if terminated or error.end != len(raw) or error.reason != "unexpected end of data":
                    invalid(path, line, f"invalid UTF-8 ({error.reason})")
                text = raw[:error.start].decode(encoding)
                utf8_cut_short = True
            try:
                entry = json.loads(text, parse_constant=reject_constant)
            except json.JSONDecodeError as error:
                if (not terminated and looks_truncated(text, error)
                        and (not utf8_cut_short or error.msg.startswith("Unterminated string"))):
                    yield line, None
                    return
                invalid(path, line, f"invalid JSON ({error.msg})")
            except ValueError as error:
                invalid(path, line, str(error))
            if utf8_cut_short:
                invalid(path, line, "unexpected trailing UTF-8 bytes")
            if not isinstance(entry, dict):
                invalid(path, line, "expected a JSON object")
            yield line, entry


def check_envelope(path, line, record, previous, session_id):
    version = record.get("JournalVersion")
    if type(version) is not int or version != 1:
        invalid(path, line, f"unsupported journal version {version!r}")
    identifier = record.get("SessionId")
    if not isinstance(identifier, str) or not identifier.strip():
        invalid(path, line, "missing SessionId")
    if session_id is not None and identifier != session_id:
        invalid(path, line, "SessionId does not match the previous records")
    sequence = record.get("Sequence")
    if type(sequence) is not int or sequence <= previous:
        invalid(path, line, "Sequence must be a strictly increasing positive integer")
    kind = record.get("Kind")
    if not isinstance(kind, str) or not kind.strip():
        invalid(path, line, "missing Kind")
    for field in ("ActiveSeconds", "WallSeconds", "WorldSeconds"):
        value = record.get(field)
        if type(value) is not int and (type(value) is not float or not math.isfinite(value)):
            invalid(path, line, f"{field} must be a finite number")
    if "Data" not in record:
        invalid(path, line, "missing Data field")


def check_opportunity_id(path, line, data, required):
    identifier = data.get("OpportunityId")
    if not required and identifier is None:
        return None
    if (isinstance(identifier, str) and identifier.strip()) or (type(identifier) is int and identifier > 0):
        return identifier
    invalid(path, line, "OpportunityId must be a non-empty string or positive integer")


def read_round(path):
    header = footer = last = None
    truncated = False
    session_id = None
    previous_sequence = sequence_gaps = recorded = 0
    opportunities = {}
    selections = []

    for line, record in read_records(path):
        if record is None:
            truncated = True
            print(f"Warning: {path}:{line}: ignored incomplete trailing row.", file=sys.stderr)
            break
        check_envelope(path, line, record, previous_sequence, session_id)
        if footer is not None:
            invalid(path, line, "record appears after round_end")
        session_id = record["SessionId"]
        sequence_gaps += record["Sequence"] - previous_sequence - 1
        previous_sequence = record["Sequence"]
        recorded += 1
        last = record
        kind, data = record["Kind"], record["Data"]
        if kind not in ("round_start", "round_end", "opportunity_open", "opportunity_close", "selection"):
            continue
        if not isinstance(data, dict):
            invalid(path, line, f"{kind} Data must be an object")
        if kind == "round_start":
            if recorded != 1:
                invalid(path, line, "round_start must be the first record")
            header = data
        elif kind == "round_end":
            if not isinstance(data.get("Summary"), dict):
                invalid(path, line, "round_end Summary must be an object")
            dropped = data.get("DroppedRecords")
            if dropped is not None and (type(dropped) is not int or dropped < 0):
                invalid(path, line, "DroppedRecords must be a non-negative integer")
            footer = data
        elif kind == "selection":
            check_opportunity_id(path, line, data, required=False)
            selections.append(record)
        else:
            identifier = check_opportunity_id(path, line, data, required=True)
            pair = opportunities.setdefault(identifier, {})
            if kind in pair:
                invalid(path, line, f"duplicate {kind} for opportunity {identifier!r}")
            if kind == "opportunity_open" and "opportunity_close" in pair:
                invalid(path, line, f"opportunity {identifier!r} opens after closing")
            if "opportunity_open" in pair:
                opened = pair["opportunity_open"]["Data"]
                if opened.get("TargetId") != data.get("TargetId"):
                    invalid(path, line, f"TargetId changed within opportunity {identifier!r}")
            pair[kind] = record

    keys = {"SessionId": session_id, "SourcePath": str(path)}
    rows = [
        opportunity_row(keys, identifier, pair.get("opportunity_open"), pair.get("opportunity_close"))
        for identifier, pair in opportunities.items()
    ]
    selection_rows = [selection_row(keys, record, opportunities) for record in selections]
    missing_start = sum(not row["StartRecorded"] for row in rows)
    missing_end = sum(not row["EndRecorded"] for row in rows)
    unlinked = sum(not row["OpportunityStartRecorded"] for row in selection_rows)
    summary = footer["Summary"] if footer else {}
    dropped = footer.get("DroppedRecords") if footer else None
    complete = header is not None and footer is not None and not truncated and dropped == 0 and sequence_gaps == 0
    round_row = {
        **keys,
        **pick(header or {}, (
            "Game", "GameVersion", "ParticipantCode", "InputSource", "CapturePoses",
            "StartedUtc", "Settings", "Calibration", "Environment",
        )),
        **pick(summary, (
            "EndedUtc", "EndReason", "Score", "SuccessfulSelections", "ElapsedSeconds",
            "ActiveSeconds", "PausedSeconds", "WallSeconds",
        )),
        "JournalVersion": last["JournalVersion"] if last else None,
        "Complete": complete,
        "StartRecorded": header is not None,
        "EndRecorded": footer is not None,
        "TruncatedTail": truncated,
        "LastRecordedActiveSeconds": last["ActiveSeconds"] if last else None,
        "LastRecordedWallSeconds": last["WallSeconds"] if last else None,
        "RecordedRows": recorded,
        "SequenceGaps": sequence_gaps,
        "DroppedRecords": dropped,
        "OpportunityStarts": len(rows) - missing_start,
        "OpportunityEnds": len(rows) - missing_end,
        "OpportunitiesMissingStart": missing_start,
        "OpportunitiesMissingEnd": missing_end,
        "SelectionsMissingOpportunityStart": unlinked,
        "OpportunityDenominatorsComplete": complete and not (missing_start or missing_end or unlinked),
    }
    return round_row, rows, selection_rows


def pick(record, fields):
    return {field: record.get(field) for field in fields}


def opportunity_row(keys, identifier, opened, closed):
    start, end = opened or {}, closed or {}
    start_data, end_data = start.get("Data", {}), end.get("Data", {})
    return {
        **keys,
        **pick(start_data or end_data, ("TargetId", "TargetKind", "TargetIndex")),
        **pick(start_data or end_data, ("InputModes", "TargetPosition", "CalibratedTargetPosition")),
        **pick(end_data, ("DurationSeconds", "EndReason", "Censored")),
        "OpportunityId": identifier,
        "StartRecorded": opened is not None,
        "EndRecorded": closed is not None,
        "OpenSequence": start.get("Sequence"),
        "CloseSequence": end.get("Sequence"),
        "StartedActiveSeconds": start.get("ActiveSeconds", end_data.get("StartedActiveSeconds")),
        "EndedActiveSeconds": end.get("ActiveSeconds"),
        "StartedWallSeconds": start.get("WallSeconds"),
        "EndedWallSeconds": end.get("WallSeconds"),
        "StartedWorldSeconds": start.get("WorldSeconds"),
        "EndedWorldSeconds": end.get("WorldSeconds"),
        "OpenContext": start_data.get("Context"),
        "CloseContext": end_data.get("Context"),
    }


def selection_row(keys, record, opportunities):
    data = record["Data"]
    opportunity = opportunities.get(data.get("OpportunityId"), {})
    return {
        **keys,
        **pick(record, ("Sequence", "ActiveSeconds", "WallSeconds", "WorldSeconds")),
        **pick(data, (
            "TargetId", "Kind", "Method", "Points", "OpportunityId", "TimeToSelection",
            "TimeFromOpportunitySeconds", "WorldCreatedSeconds", "AvailableSessionSeconds",
            "WorldPosition", "CalibratedPosition", "Detail",
        )),
        "OpportunityStartRecorded": "opportunity_open" in opportunity,
    }


def write_row(writer, row):
    writer.writerow({
        key: json.dumps(value, ensure_ascii=False, separators=(",", ":")) if isinstance(value, (dict, list, bool)) else value
        for key, value in row.items()
    })


def write_exports(journals, destination):
    for name in TABLES:
        if (destination / name).exists():
            raise ExportError(f"Output already exists: {destination / name}. Choose another output directory.")
    destination.mkdir(parents=True, exist_ok=True)

    # Keep partial exports private until all journals have been validated.
    with TemporaryDirectory(prefix=".round-logs-", dir=destination) as staging:
        scratch = Path(staging)
        seen_sessions = {}
        with ExitStack() as handles:
            writers = {}
            for name, fields in TABLES.items():
                handle = handles.enter_context((scratch / name).open("w", encoding="utf-8", newline=""))
                writers[name] = csv.DictWriter(handle, fields)
                writers[name].writeheader()
            for path in journals:
                round_row, opportunities, selections = read_round(path)
                session = round_row["SessionId"]
                if session is not None:
                    if session in seen_sessions:
                        raise ExportError(f"SessionId {session!r} appears in both {seen_sessions[session]} and {path}. Supply one copy.")
                    seen_sessions[session] = path
                write_row(writers["rounds.csv"], round_row)
                for row in opportunities:
                    write_row(writers["opportunities.csv"], row)
                for row in selections:
                    write_row(writers["selections.csv"], row)
        published = []
        try:
            for name in TABLES:
                target = destination / name
                with target.open("xb") as target_file:
                    published.append(target)
                    with (scratch / name).open("rb") as source_file:
                        shutil.copyfileobj(source_file, target_file)
        except OSError:
            for target in published:
                target.unlink()
            raise


def main(argv=None):
    parser = argparse.ArgumentParser(
        description="Export SkySuite round journals to rounds.csv, opportunities.csv and selections.csv. "
        "Join tables on SessionId and match opportunities on OpportunityId within each session.",
        epilog="Incomplete rounds stay in the output. Blank cells indicate missing values, and observed counts "
        "can be lower bounds when OpportunityDenominatorsComplete is false. Existing files are preserved.",
    )
    parser.add_argument("paths", nargs="+", type=Path, metavar="PATH", help="journal files or directories searched recursively for round.jsonl")
    parser.add_argument("--output-dir", required=True, type=Path, metavar="DIRECTORY", help="destination for new CSVs")
    args = parser.parse_args(argv)
    try:
        journals = discover(args.paths)
        write_exports(journals, args.output_dir.resolve())
    except (ExportError, OSError) as error:
        parser.exit(1, f"Export failed: {error}\n")
    print(f"Exported {len(journals)} round journal(s) to {args.output_dir.resolve()}.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
