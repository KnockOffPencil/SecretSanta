# SecretSanta Desktop - Project Design

## 1. Project Overview

### Purpose

Describe what the application does and why it exists.

### Goals

- What problems should the application solve?
- Who will use it?
- What are the primary capabilities?

### Scope

Define what the application will and will not do.

## 2. Technology Stack

- Language: C#
- Framework: .NET 11
- Application Type: Desktop
- UI Framework: TBD
- Data Storage: TBD

## 3. Core Features

Describe each major feature.

### Feature 1: Secret Santa Assignment

- Every participant must be assigned exactly one recipient.
- Every participant must receive exactly one giver.
- Participants cannot be assigned themselves.
- Assignments must be randomized.
- Optionally prevent repeated giver-recipient pairings.
- Historical restrictions are evaluated against the most recent
  event in which both participants participated.
- Participants without shared history have no restriction.
- If valid assignments cannot be generated, notify the organizer
  without exposing assignment details.

### Feature 2: Assignment Export

- Export one text file per giver.
- Name each file using the giver's full name.
- Include giver, receiver, and event year in each file.
- Organize exports by event/year.
- Prevent accidental file overwrites.
- Do not display assignments within the application.
- Assignment confidentiality relies on organizer discretion.
- Email integration is outside the initial project scope.

### Feature 3: Event History

- Save completed events locally.
- Preserve participant and assignment history.
- Use historical assignments to enforce optional restrictions.
- Historical records must remain valid even when participant
  information changes.

## Feature 4: Adding Participats

- Participants must be added or imported into the program.
- Participants must be selected to participate in the event after importation.
- Participants can be deleted from the program.

## 4. Application Architecture

### Components

Identify the major components of the application.

### Responsibilities

Explain what each component is responsible for.

### Dependencies

Describe how components interact.

## 5. Data Design

### Entities

List the objects the application manages.

### Relationships

Explain how those objects relate.

### Persistence

Explain how information is stored and retrieved.

## 6. User Interface

### Main Window

Describe the main application window.

### Navigation

Explain how users move between screens.

### User Workflows

Describe the steps users take to complete tasks.

## 7. Business Rules

Document rules that govern application behavior.

Examples:

- Participants cannot be assigned to themselves.
- Assignments must satisfy configured restrictions.
- Each participant receives exactly one recipient.

## 8. Error Handling

Describe how the application handles:

- Invalid input
- Missing information
- Assignment failures
- Storage failures

## 9. Future Enhancements

List features intentionally postponed.

## 10. Development Status

### Completed

-

### In Progress

-

### Planned

-
