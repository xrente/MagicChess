using System;
using System.Collections.Generic;

[Serializable]
public class AssignedSkillsDTO
{
    public string pieceID;
    public List<string> skills = new List<string>();
    public string ultimateSkillID;
}

[Serializable]
public class PresetDTO
{
    public int presetIndex;
    public List<AssignedSkillsDTO> assignedPerPiece = new List<AssignedSkillsDTO>();
}
