# Light Frame

Light Frame is a lightweight, async-first host–module–component architecture for .NET. It gives applications a shared structural model built around applications, modules, and components while leaving the actual design choices to the developer.

## Overview

Light Frame does not impose a single application structure. Instead, each team decides how the architecture should be organized:

- whether the application contains one module or many
- which components belong to each module
- which features are required and which are optional
- where extension points should exist

For very small applications, it is still perfectly valid to use just an application, or an application with a single module and no components at all. The framework is intentionally flexible, and the minimum requirement remains one application.

If a module defines a component as required, that component becomes part of the module's essential functionality and the system cannot operate without it.
